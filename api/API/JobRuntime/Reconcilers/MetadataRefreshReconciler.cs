using API.JobRuntime.Interfaces;
using API.JobRuntime.Handlers;
using API.Schema.JobsContext;
using API.Schema.SeriesContext;
using Microsoft.EntityFrameworkCore;

namespace API.JobRuntime.Reconcilers;

/// <summary>
/// Periodically enqueues a <see cref="RefreshExternalMetadataHandler"/> job for every tracked series.
/// Replaces the bulk UpdateMetadataWorker; deduped per series.
/// </summary>
public class MetadataRefreshReconciler(SeriesContext series, IJobStore store, IClock clock) : IReconciler
{
    public static string DedupKey(string seriesId) => $"refresh-metadata:{seriesId}";

    /// <summary>Enqueues a metadata-refresh job for each tracked series with a metadata entry, deduped.
    /// Finished (Completed/Cancelled) series are skipped: a series only has an entry once it's been linked
    /// (which fetches inline), so its external metadata is already on hand and won't change — re-enqueuing
    /// it every 12h is wasted load. Mirrors <see cref="SeriesChapterSyncReconciler"/>'s finished-series gate.</summary>
    public async Task<int> ReconcileAsync(CancellationToken ct)
    {
        HashSet<string> finished = (await series.Series
            .Where(s => s.ReleaseStatus == SeriesReleaseStatus.Completed || s.ReleaseStatus == SeriesReleaseStatus.Cancelled)
            .Select(s => s.Key)
            .ToListAsync(ct)).ToHashSet();

        List<string> mangaIds = (await series.SeriesSourceIds
            .Where(m => m.UseForDownload)
            .Join(series.MetadataEntries, mcId => mcId.ObjId, e => e.SeriesId, (_, e) => e.SeriesId)
            .Distinct()
            .ToListAsync(ct))
            .Where(id => !finished.Contains(id))
            .ToList();

        foreach (string seriesId in mangaIds)
            await store.EnqueueAsync(new Job(RefreshExternalMetadataHandler.Type,
                RefreshExternalMetadataHandler.PayloadFor(seriesId), clock.UtcNow,
                resourceKey: seriesId, dedupKey: DedupKey(seriesId)), ct);

        return mangaIds.Count;
    }
}
