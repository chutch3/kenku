using API.Jobs;
using API.Platform;
using API.Schema.SeriesContext;
using API.Volumes.Dtos;
using API.Volumes.Matching;
using API;
using log4net;
using Microsoft.EntityFrameworkCore;
using JobEntity = API.Schema.JobsContext.Job;

namespace API.Volumes;

public enum VolumeJobStatus
{
    Accepted,
    SeriesNotFound,
    VolumeNotFound,
    Conflict
}

/// <summary>The result of asking for a bundle or unbundle: the queued job, or why nothing was queued.</summary>
public record VolumeJobOutcome(VolumeJobStatus Status, string? JobKey = null, string? Message = null);

/// <summary>
/// The volume operations: listing a series' volumes, assigning volumes by hand, requesting a bundle or
/// unbundle, the unresolved dashboard, and resolving a series' volumes (match it to its external entry, apply
/// the exact sources, then guess from cover colour). Matching, the exact sources, the colour heuristic and
/// bundling each sit in their own class behind this one.
/// </summary>
public class VolumeService(KenkuSettings settings, IJobStore jobStore, IClock clock, VolumeBundler bundler,
    SeriesMatcher matcher, ExactVolumeSources exactSources, ColorVolumeHeuristic heuristic, Sources.SourceRegistry? sources = null)
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(VolumeService));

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
            await matcher.AutoMatchAsync(context, manga, chapters, ct);

        // A user-confirmed link is always synced from its source, regardless of the global auto-resolution
        // strategy — this is the manual "refresh from metadata source" path (absorbed from RefreshMetadataSource).
        bool confirmed = manga.MetadataSource?.Status == MetadataSourceStatus.Confirmed;
        bool exactAllowed = confirmed || settings.VolumeResolutionStrategy
            is VolumeResolutionStrategy.ExactOnly or VolumeResolutionStrategy.ExactThenGuess;

        // Step 1: exact sources — merged by confidence, re-runnable, never overriding a manual fix.
        if (exactAllowed)
            await exactSources.ApplyAsync(manga, chapters, ct);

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

        if (await context.Sync(ct, typeof(VolumeService), nameof(ResolveAsync)) is { success: false } err)
            Log.Error($"Failed to save volume updates for {manga.Name}: {err.exceptionMessage}");
    }

    public Task RunBundleActionAsync(SeriesContext context, string seriesKey, int volume, BundleAction action, CancellationToken ct) =>
        action switch
        {
            BundleAction.Bundle => bundler.BundleAsync(context, seriesKey, volume, ct),
            BundleAction.Unbundle => bundler.UnbundleAsync(context, seriesKey, volume, ct),
            _ => bundler.ReconcileAsync(context, seriesKey, volume, ct)
        };

    /// <summary>Volumes and chapters for a series, grouped by volume number, or null if the series does not exist.</summary>
    public async Task<VolumeListResult?> GetVolumesAsync(SeriesContext context, string seriesId, CancellationToken ct)
    {
        Series? series = await context.Series
            .Include(m => m.Library)
            .Include(m => m.Chapters)
            .ThenInclude(c => c.SourceIds)
            .FirstOrDefaultAsync(m => m.Key == seriesId, ct);

        if (series is null)
            return null;

        Dictionary<int, VolumeMetadata> volumeMetaByNumber = await context.VolumeMetadata
            .Where(v => v.SeriesId == seriesId)
            .ToDictionaryAsync(v => v.VolumeNumber, ct);

        string namingScheme = settings.ChapterNamingScheme;

        foreach (Chapter chapter in series.Chapters)
            chapter.ParentSeries = series;

        // A pure string comparison between the stored file name and what the naming scheme would produce.
        int filesNeedReorganizing = series.Chapters
            .Where(c => !c.IsBundled && c.FileName != null)
            .Count(c => c.FileName != c.GetArchiveFileName(namingScheme));

        Dictionary<int, VolumeBundleStatus> bundleStatusByVolume = VolumeBundlePolicy.Classify(series).ToDictionary(s => s.VolumeNumber);

        var assignedChapters = series.Chapters
            .Where(c => c.VolumeNumber.HasValue)
            .GroupBy(c => c.VolumeNumber!.Value)
            .OrderBy(g => g.Key)
            .ToList();

        List<VolumeEntry> volumes = assignedChapters.Select(group =>
        {
            int volNum = group.Key;
            volumeMetaByNumber.TryGetValue(volNum, out VolumeMetadata? meta);
            bundleStatusByVolume.TryGetValue(volNum, out VolumeBundleStatus? bundleStatus);

            var chapters = group
                .OrderBy(c => c.ChapterNumber, StringComparer.OrdinalIgnoreCase)
                .Select(c => new Chapters.Dtos.ChapterFileEntry(
                    ChapterId: c.Key,
                    ChapterNumber: c.ChapterNumber,
                    FileName: c.FileName,
                    FileExistsOnDisk: c.FullArchiveFilePath != null && File.Exists(c.FullArchiveFilePath),
                    IsBundled: c.IsBundled,
                    MetadataConfidence: c.MetadataConfidence?.ToString()))
                .ToList();

            return new VolumeEntry(
                VolumeNumber: volNum,
                Title: meta?.Title,
                IsBundled: meta?.ArchiveFileName != null,
                ArchiveFileName: meta?.ArchiveFileName,
                ChapterCount: chapters.Count,
                Chapters: chapters,
                DownloadedChapterCount: bundleStatus?.DownloadedChapters ?? group.Count(c => c.Downloaded),
                BundleState: bundleStatus?.State ?? VolumeBundleState.NotApplicable,
                BundleReason: bundleStatus?.Reason ?? string.Empty);
        }).ToList();

        var unassigned = series.Chapters
            .Where(c => !c.VolumeNumber.HasValue)
            .OrderBy(c => c.ChapterNumber, StringComparer.OrdinalIgnoreCase)
            .Select(c => new Chapters.Dtos.ChapterFileEntry(
                ChapterId: c.Key,
                ChapterNumber: c.ChapterNumber,
                FileName: c.FileName,
                FileExistsOnDisk: c.FullArchiveFilePath != null && File.Exists(c.FullArchiveFilePath),
                IsBundled: c.IsBundled,
                MetadataConfidence: null))
            .ToList();

        return new VolumeListResult(filesNeedReorganizing, series.LibraryLayout, volumes, unassigned);
    }

    /// <summary>
    /// Assigns volumes to chapters by chapter number, with manual confidence, and marks the series' metadata
    /// source Manual and Confirmed. Chapter numbers that match no chapter are reported, not failed. Null if the
    /// series does not exist.
    /// </summary>
    public async Task<BulkAssignmentResult?> AssignVolumesAsync(SeriesContext context, string seriesId,
        IReadOnlyDictionary<string, int> assignments, CancellationToken ct)
    {
        Series? series = await context.Series
            .Include(m => m.Chapters)
            .Include(m => m.MetadataSource)
            .FirstOrDefaultAsync(m => m.Key == seriesId, ct);

        if (series is null)
            return null;

        var notFound = new List<string>();
        int applied = 0;

        foreach ((string chapterNumber, int volumeNumber) in assignments)
        {
            Chapter? chapter = series.Chapters
                .FirstOrDefault(c => string.Equals(c.ChapterNumber, chapterNumber, StringComparison.OrdinalIgnoreCase));

            if (chapter is null)
            {
                notFound.Add(chapterNumber);
                continue;
            }

            chapter.AssignVolume(volumeNumber, MetadataConfidence.Manual);
            applied++;
        }

        if (series.MetadataSource is not null)
        {
            series.MetadataSource.SourceType = MetadataSourceType.Manual;
            series.MetadataSource.Status = MetadataSourceStatus.Confirmed;
        }

        await context.Sync(ct, typeof(VolumeService), nameof(AssignVolumesAsync));

        return new BulkAssignmentResult(applied, notFound);
    }

    /// <summary>
    /// Assigns one chapter's volume by hand, or clears it when <paramref name="volumeNumber"/> is null. A null
    /// result with no error means the chapter does not exist.
    /// </summary>
    public async Task<(ChapterVolumeAssignmentResult? Result, string? Error)> AssignChapterVolumeAsync(
        SeriesContext context, string chapterId, int? volumeNumber, CancellationToken ct)
    {
        if (await context.Chapters.FirstOrDefaultAsync(c => c.Key == chapterId, ct) is not { } chapter)
            return (null, null);

        if (volumeNumber is not null)
            chapter.AssignVolume(volumeNumber, MetadataConfidence.Manual);
        else
            chapter.AssignVolume(null, null);

        if (await context.Sync(ct, typeof(VolumeService), nameof(AssignChapterVolumeAsync)) is { success: false } failure)
            return (null, failure.exceptionMessage);

        return (new ChapterVolumeAssignmentResult(chapter.Key, chapter.ChapterNumber, chapter.VolumeNumber,
            chapter.MetadataConfidence?.ToString()), null);
    }

    /// <summary>Queues a job that bundles a volume's loose chapter files into one archive.</summary>
    public async Task<VolumeJobOutcome> RequestBundleAsync(SeriesContext context, string seriesId, int volumeNumber, CancellationToken ct)
    {
        if (!await context.Series.AnyAsync(m => m.Key == seriesId, ct))
            return new VolumeJobOutcome(VolumeJobStatus.SeriesNotFound);

        // VolumeMetadata is derived on demand by the bundler, so its absence is not an error;
        // what matters is whether there are unbundled chapters with files to bundle.
        bool hasUnbundledChapters = await context.Chapters
            .AnyAsync(c => c.ParentSeriesId == seriesId
                           && c.VolumeNumber == volumeNumber
                           && !c.IsBundled
                           && c.FileName != null, ct);
        if (!hasUnbundledChapters)
            return new VolumeJobOutcome(VolumeJobStatus.Conflict, Message: "No unbundled chapters with files exist for this volume");

        JobEntity job = await Enqueue(seriesId, volumeNumber, BundleAction.Bundle, ct);
        return new VolumeJobOutcome(VolumeJobStatus.Accepted, job.Key);
    }

    /// <summary>
    /// Queues a job that splits a bundled volume back into chapter files. The outcome carries a warning
    /// message when the volume has no recorded chapter map, since the unbundle may then be incomplete.
    /// </summary>
    public async Task<VolumeJobOutcome> RequestUnbundleAsync(SeriesContext context, string seriesId, int volumeNumber, CancellationToken ct)
    {
        if (!await context.Series.AnyAsync(m => m.Key == seriesId, ct))
            return new VolumeJobOutcome(VolumeJobStatus.SeriesNotFound);

        VolumeMetadata? volumeMetadata = await context.VolumeMetadata
            .FirstOrDefaultAsync(v => v.SeriesId == seriesId && v.VolumeNumber == volumeNumber, ct);
        if (volumeMetadata is null)
            return new VolumeJobOutcome(VolumeJobStatus.VolumeNotFound);

        if (volumeMetadata.ArchiveFileName is null)
            return new VolumeJobOutcome(VolumeJobStatus.Conflict, Message: "Volume is not bundled");

        bool hasMaps = await context.BundleChapterMaps.AnyAsync(m => m.VolumeKey == volumeMetadata.Key, ct);
        string? warning = hasMaps ? null : "No chapter map found; unbundle may be incomplete";

        JobEntity job = await Enqueue(seriesId, volumeNumber, BundleAction.Unbundle, ct);
        return new VolumeJobOutcome(VolumeJobStatus.Accepted, job.Key, warning);
    }

    /// <summary>Series that have downloaded chapters with no volume, or no file name recorded.</summary>
    public async Task<UnresolvedDashboardResult> GetUnresolvedAsync(SeriesContext context, CancellationToken ct)
    {
        var entries = await context.Series
            .Where(m => m.LibraryId != null)
            .Select(m => new
            {
                m.Key,
                m.Name,
                UnresolvedChapterCount = context.Chapters.Count(c =>
                    c.ParentSeriesId == m.Key && c.Downloaded && c.VolumeNumber == null),
                MissingFileCount = context.Chapters.Count(c =>
                    c.ParentSeriesId == m.Key && c.Downloaded && c.FileName == null)
            })
            .Where(m => m.UnresolvedChapterCount > 0 || m.MissingFileCount > 0)
            .ToListAsync(ct);

        return new UnresolvedDashboardResult(entries
            .Select(e => new UnresolvedSeriesEntry(e.Key, e.Name, e.UnresolvedChapterCount, e.MissingFileCount))
            .ToList());
    }

    private Task<JobEntity> Enqueue(string seriesId, int volumeNumber, BundleAction action, CancellationToken ct) =>
        jobStore.EnqueueAsync(new JobEntity(ReconcileVolumeBundleHandler.Type,
            ReconcileVolumeBundleHandler.PayloadFor(seriesId, volumeNumber, action), clock.UtcNow,
            resourceKey: seriesId), ct);
}
