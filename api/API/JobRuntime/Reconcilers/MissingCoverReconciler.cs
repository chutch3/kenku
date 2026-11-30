using API.JobRuntime.Interfaces;
using API.JobRuntime.Handlers;
using API.Schema.JobsContext;
using API.Schema.SeriesContext;
using Microsoft.EntityFrameworkCore;

namespace API.JobRuntime.Reconcilers;

/// <summary>
/// Enqueues a <see cref="DownloadCoverHandler"/> job for each wanted series whose cover is not in the cache.
/// Sources without a cover URL (indexer/torrent-sourced) are skipped, since their jobs could only fail; and
/// it is one job per series rather than per source, because the cover URL belongs to the series.
/// </summary>
public class MissingCoverReconciler(SeriesContext series, IJobStore store, KenkuSettings settings, IClock clock) : IReconciler
{
    public static string DedupKey(string seriesKey) => $"cover:{seriesKey}";

    public async Task<int> ReconcileAsync(CancellationToken ct)
    {
        var sources = await series.SeriesSourceIds
            .Where(m => m.UseForDownload && m.Obj.CoverUrl != null && m.Obj.CoverUrl != "")
            .Select(m => new { m.Key, m.ObjId, m.Obj.CoverFileNameInCache })
            .ToListAsync(ct);

        var missing = sources
            .Where(s => s.CoverFileNameInCache is null
                        || !File.Exists(Path.Join(settings.CoverImageCacheOriginal, s.CoverFileNameInCache)))
            .GroupBy(s => s.ObjId)
            .Select(g => g.First())
            .ToList();

        foreach (var source in missing)
            await store.EnqueueAsync(new Job(DownloadCoverHandler.Type,
                DownloadCoverHandler.PayloadFor(source.Key), clock.UtcNow,
                resourceKey: source.ObjId, dedupKey: DedupKey(source.ObjId)), ct);

        return missing.Count;
    }
}
