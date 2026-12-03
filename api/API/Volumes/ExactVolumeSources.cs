using API.Schema.SeriesContext;
using log4net;

namespace API.Volumes;

/// <summary>
/// Gathers chapter-to-volume maps from the external catalogues that know them exactly and applies them.
/// </summary>
public class ExactVolumeSources(IMangaDexVolumeResolver mangaDexVolumeResolver, IEnumerable<IVolumeResolver>? volumeResolvers = null)
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(ExactVolumeSources));

    /// <summary>
    /// Runs the exact metadata sources (currently MangaDex), merges them by confidence, and applies
    /// the resulting changes. Manual assignments are never touched and a stronger existing assignment
    /// is never downgraded — see <see cref="VolumeAssignmentMerger"/>.
    /// </summary>
    public async Task ApplyAsync(Series manga, List<Chapter> chapters, CancellationToken ct)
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
}
