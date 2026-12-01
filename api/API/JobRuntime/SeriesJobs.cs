using API.JobRuntime.Handlers;
using API.JobRuntime.Interfaces;
using API.JobRuntime.Reconcilers;
using API.Schema.JobsContext;
using API.Schema.SeriesContext;

namespace API.JobRuntime;

/// <summary>
/// The standard jobs queued whenever a series source should be (re)pulled. Owns the enqueue
/// conventions — dedup keys shared with the reconcilers so manual triggers coalesce with scheduled
/// ticks, and the series as resource key for per-series fairness — so they live in one place instead
/// of being repeated at every call site.
/// </summary>
public class SeriesJobs(IJobStore jobStore, IClock clock, KenkuSettings settings)
{
    public async Task EnqueueCoverAndSyncAsync(SourceId<Series> source, CancellationToken ct)
    {
        await EnqueueCoverAsync(source, ct);
        await EnqueueSyncAsync(source, ct);
    }

    public Task EnqueueCoverAsync(SourceId<Series> source, CancellationToken ct) =>
        jobStore.EnqueueAsync(new Job(DownloadCoverHandler.Type,
            DownloadCoverHandler.PayloadFor(source.Key), clock.UtcNow,
            resourceKey: source.ObjId, dedupKey: MissingCoverReconciler.DedupKey(source.ObjId)), ct);

    /// <summary>A forced cover refresh; its own dedup key, so a queued missing-cover fetch can't absorb it.</summary>
    public Task<Job> EnqueueCoverRefreshAsync(SourceId<Series> source, CancellationToken ct) =>
        jobStore.EnqueueAsync(new Job(DownloadCoverHandler.Type,
            DownloadCoverHandler.PayloadFor(source.Key, refresh: true), clock.UtcNow,
            resourceKey: source.ObjId, dedupKey: $"cover-refresh:{source.ObjId}"), ct);

    /// <summary>Syncs in the configured <see cref="KenkuSettings.DownloadLanguage"/>.</summary>
    public Task EnqueueSyncAsync(SourceId<Series> source, CancellationToken ct) =>
        jobStore.EnqueueAsync(new Job(SyncSeriesChaptersHandler.Type,
            SyncSeriesChaptersHandler.PayloadFor(source.Key, settings.DownloadLanguage), clock.UtcNow,
            resourceKey: source.ObjId, dedupKey: SeriesChapterSyncReconciler.DedupKey(source.Key)), ct);
}
