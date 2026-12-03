using System.Text.RegularExpressions;
using API.Schema.SeriesContext;
using API;
using API.Metadata;
using API.Volumes.Matching;
using log4net;
using Microsoft.EntityFrameworkCore;

namespace API.Volumes;

/// <summary>
/// Resolves a single series' chapter→volume assignments: establishes/refreshes its MangaDex link
/// (id-match over fuzzy score), applies exact sources merged by confidence, then fills the rest with the
/// colour-cover heuristic — never clobbering a manual assignment. This is the domain logic behind the
/// ResolveSeriesVolumes job handler.
/// </summary>
public class VolumeResolutionService(
    KenkuSettings settings,
    IMangaDexVolumeResolver mangaDexVolumeResolver,
    IMangaDexSearchService mangaDexSearchService,
    ColorVolumeHeuristic heuristic,
    SeriesMatcher matcher,
    IEnumerable<IVolumeResolver>? volumeResolvers = null,
    Sources.SourceRegistry? sources = null)
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(VolumeResolutionService));

    public async Task ResolveAsync(SeriesContext context, string seriesId, CancellationToken ct)
    {
        var manga = await context.Series
            .Include(m => m.SourceIds)
            .Include(m => m.Library)
            .Include(m => m.MetadataSource)
            .FirstOrDefaultAsync(m => m.Key == seriesId, ct);

        if (manga is null)
        {
            Log.Warn($"Series {seriesId} not found in database; skipping.");
            return;
        }

        // Volume mapping is a manga concept; MangaDex has nothing to say about a comic, and a fuzzy
        // auto-match against it can only mislink. Comics stay untouched.
        if (sources is not null && Sources.SeriesContentType.IsComic(manga, sources))
        {
            Log.Debug($"{manga.Name} is comic-content; skipping volume resolution.");
            return;
        }

        // Load ALL chapters, downloaded or not. Exact sources (MangaDex/Wikipedia) map chapter
        // number -> volume and need no files, so they can place a chapter long before it downloads —
        // the full volume layout should be visible up front. Only the color heuristic below is gated
        // on the downloaded .cbz. We also load already-assigned chapters so an exact source can correct
        // a stale heuristic guess on a later run; manual assignments are protected inside the merger.
        var chapters = await context.Chapters
            .Where(c => c.ParentSeriesId == seriesId)
            .ToListAsync(ct);

        if (chapters.Count == 0)
            return;

        chapters = chapters.OrderBy(c => c, new Chapter.ChapterComparer()).ToList();
        int unresolved = chapters.Count(c => c.VolumeNumber == null);
        Log.Info($"Resolving volumes for {manga.Name} ({chapters.Count} chapters, {unresolved} unresolved)...");

        // Establish/refresh a MangaDex link. Always attempt for an Unlinked series; also re-attempt for a
        // NoMatch/Ambiguous series that now carries an AniList link we can match on. Never re-touch a
        // series that is already confidently linked (AutoMatched/Confirmed).
        bool confidentlyLinked = manga.MetadataSource?.Status
            is MetadataSourceStatus.AutoMatched or MetadataSourceStatus.Confirmed;
        if (!confidentlyLinked &&
            (manga.MetadataSource?.Status == MetadataSourceStatus.Unlinked || SeriesMatcher.AniListIdOf(manga) is not null))
            await TryAutoMatch(context, manga, chapters, ct);

        // A user-confirmed link is always synced from its source, regardless of the global auto-resolution
        // strategy — this is the manual "refresh from metadata source" path (absorbed from RefreshMetadataSource).
        bool confirmed = manga.MetadataSource?.Status == MetadataSourceStatus.Confirmed;
        bool exactAllowed = confirmed || settings.VolumeResolutionStrategy
            is VolumeResolutionStrategy.ExactOnly or VolumeResolutionStrategy.ExactThenGuess;

        // Step 1: exact sources — merged by confidence, re-runnable, never overriding a manual fix.
        if (exactAllowed)
            await ApplyExactSources(manga, chapters, ct);

        // Record the sync time for a confirmed source so the UI can show "last refreshed".
        if (confirmed)
            manga.MetadataSource!.LastSyncedAt = DateTime.UtcNow;

        // Step 2: color heuristic fills whatever the exact sources couldn't; anything still
        // unresolved is intentionally left loose for the user to assign.
        if (settings.VolumeResolutionStrategy == VolumeResolutionStrategy.ExactThenGuess)
        {
            // The heuristic inspects the downloaded .cbz, so it can only consider chapters with a file.
            var stillUnresolved = chapters
                .Where(c => c.VolumeNumber == null && c.Downloaded && c.FileName != null)
                .ToList();
            if (stillUnresolved.Count > 0)
            {
                int startVolume = chapters.Where(c => c.VolumeNumber != null)
                    .Select(c => c.VolumeNumber!.Value).DefaultIfEmpty(0).Max();
                await heuristic.ApplyAsync(stillUnresolved, startVolume, ct);
            }
        }

        if (await context.Sync(ct, typeof(VolumeResolutionService), nameof(ResolveAsync)) is { success: false } err)
            Log.Error($"Failed to save volume updates for {manga.Name}: {err.exceptionMessage}");
    }

    /// <summary>
    /// Runs the exact metadata sources (currently MangaDex), merges them by confidence, and applies
    /// the resulting changes. Manual assignments are never touched and a stronger existing assignment
    /// is never downgraded — see <see cref="VolumeAssignmentMerger"/>.
    /// </summary>
    private async Task ApplyExactSources(Series manga, List<Chapter> chapters, CancellationToken ct)
    {
        var results = new List<VolumeResolverResult>();

        try
        {
            var mangaDexMap = await mangaDexVolumeResolver.GetChapterToVolumeMapAsync(manga, ct);
            if (mangaDexMap.Count > 0)
                results.Add(new VolumeResolverResult(MetadataConfidence.Exact, mangaDexMap));
        }
        catch (Exception ex)
        {
            Log.Error($"MangaDex volume resolution failed for {manga.Name}: {ex.Message}");
        }

        // Additional sources (e.g. Wikipedia) fill chapters MangaDex doesn't cover. MangaDex is listed
        // first, so it wins ties within the same confidence; the others contribute the holes.
        foreach (var resolver in volumeResolvers ?? [])
        {
            try
            {
                var map = await resolver.ResolveAsync(manga, chapters, ct);
                if (map.Count > 0)
                    results.Add(new VolumeResolverResult(resolver.Confidence, map));
            }
            catch (Exception ex)
            {
                Log.Error($"{resolver.SourceName} volume resolution failed for {manga.Name}: {ex.Message}");
            }
        }

        if (results.Count == 0)
            return;

        var changes = VolumeAssignmentMerger.ComputeChanges(chapters, results);
        foreach (var change in changes)
            change.Chapter.AssignVolume(change.Volume, change.Confidence);

        if (changes.Count > 0)
            Log.Info($"Applied {changes.Count} exact volume assignment(s) for {manga.Name}.");
    }

    /// <summary>
    /// Attempts to auto-match the manga against MangaDex using weighted scoring.
    /// Sets MetadataSource.Status to AutoMatched, Ambiguous, or NoMatch and saves.
    /// If AutoMatched, immediately resolves volumes via the new ExternalId.
    /// If the volume fetch returns 0 mappings, rolls back to Unlinked.
    /// </summary>
    private async Task TryAutoMatch(SeriesContext context, Series manga, List<Chapter> allChapters, CancellationToken ct)
    {
        AutoMatchDecision decision = await matcher.DecideAsync(manga, allChapters.Count, ct);

        if (decision.Kind == AutoMatchKind.SearchFailed)
            return;

        if (decision.Kind == AutoMatchKind.NoCandidates)
        {
            Log.Info($"Auto-match: no candidates found for {manga.Name}. Setting NoMatch.");
            manga.MetadataSource!.Status = MetadataSourceStatus.NoMatch;
            await context.Sync(ct, typeof(VolumeResolutionService), nameof(TryAutoMatch));
            return;
        }

        string topId = decision.TopId!;
        Log.Info($"Auto-match decision: seriesId={manga.Key} topCandidateId={topId} topScore={decision.TopScore:F4} secondScore={decision.SecondScore:F4} decision={decision.Label}");

        if (decision.Status == MetadataSourceStatus.AutoMatched)
        {
            // An id match is authoritative — persist the link even if no volumes come back yet (they can
            // arrive from the all-languages aggregate, Wikipedia, or a later run). A scored match is only
            // trusted enough to commit when it actually yields volumes; otherwise it's rolled back.
            Dictionary<string, int> map;
            try
            {
                map = await mangaDexSearchService.GetChapterToVolumeMapAsync(topId, ct);
            }
            catch (Exception ex)
            {
                Log.Error($"Auto-match volume fetch failed for {manga.Name} (externalId={topId}): {ex.Message}");
                if (!decision.ByAniListId)
                    return; // scored match: roll back on fetch failure
                map = [];
            }

            if (map.Count == 0 && !decision.ByAniListId)
            {
                Log.Info($"Auto-match succeeded for {manga.Name} but volume fetch returned 0 mappings. Rolling back to Unlinked.");
                await context.Sync(ct, typeof(VolumeResolutionService), nameof(TryAutoMatch));
                return;
            }

            // Commit the auto-match
            manga.MetadataSource!.ExternalId = topId;
            manga.MetadataSource.Status = MetadataSourceStatus.AutoMatched;
            manga.MetadataSource.MatchScore = decision.TopScore;

            // Apply volume assignments with Exact confidence, but never over a manual assignment —
            // the manual floor applies here too, not just in the merger.
            int mapped = 0;
            foreach (var chapter in allChapters)
            {
                if (chapter.MetadataConfidence == MetadataConfidence.Manual)
                    continue;
                if (map.TryGetValue(chapter.ChapterNumber, out int vol))
                {
                    chapter.AssignVolume(vol, MetadataConfidence.Exact);
                    mapped++;
                }
            }

            Log.Info($"Auto-match applied {mapped}/{allChapters.Count} volume assignments for {manga.Name}.");
        }
        else
        {
            manga.MetadataSource!.Status = decision.Status;
        }

        await context.Sync(ct, typeof(VolumeResolutionService), nameof(TryAutoMatch));
    }

}
