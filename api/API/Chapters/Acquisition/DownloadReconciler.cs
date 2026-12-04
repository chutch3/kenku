using API.Schema.JobsContext;
using API.Schema.SeriesContext;
using API;
using API.Platform;
using API.Jobs;
using API.Sources;
using log4net;

namespace API.Chapters.Acquisition;

/// <summary>
/// Periodically enqueues a <see cref="DownloadChapterHandler"/> job for every chapter wanted but not yet
/// downloaded. Replaces <c>StartNewChapterDownloadsWorker</c>: dedup (per chapter source-id) stops a
/// chapter being queued twice, the resource key (the series) gives per-series fairness so one big series
/// can't hog the pool (AF2c), and overall throughput is bounded by the dispatcher's caps + the per-host
/// rate limiter — no more blind re-queue loop (#31).
/// </summary>
public class DownloadReconciler(SeriesContext series, IJobStore store, IClock clock,
    IEnumerable<SeriesSource> connectors, KenkuSettings settings) : IReconciler
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(DownloadReconciler));

    public static string DedupKey(string sourceIdKey) => $"download:{sourceIdKey}";

    /// <summary>Enqueues the DownloadChapter job for a chapter source, deduped per source-id and keyed on its
    /// series. Shared with the torrent reconciler so both build the job the same way.</summary>
    public static Task EnqueueAsync(IJobStore store, SourceId<Chapter> chapterSourceId, DateTime now, int maxAttempts, CancellationToken ct) =>
        store.EnqueueAsync(new Job(DownloadChapterHandler.Type,
            DownloadChapterHandler.PayloadFor(chapterSourceId.Key), now,
            resourceKey: chapterSourceId.Obj.ParentSeriesId, dedupKey: DedupKey(chapterSourceId.Key),
            maxAttempts: maxAttempts), ct);

    /// <summary>
    /// Enqueues a download job for each missing chapter, deduped per source-id, keyed on its series.
    /// Torrent-kind chapters are left to the torrent module's own reconciler; they still count as wanted, so
    /// a parked failure for one that is still missing is kept. Each job carries the user-configured retry
    /// budget (<see cref="KenkuSettings.DownloadMaxAttempts"/>).
    /// </summary>
    public async Task<int> ReconcileAsync(CancellationToken ct)
    {
        DateTime now = clock.UtcNow;
        List<SourceId<Chapter>> missing = await ChapterDownloadService.GetMissingChapters(series, ct);
        var wantedDedupKeys = missing.Select(m => DedupKey(m.Key)).ToHashSet();

        // Retire parked download failures whose chapter is no longer missing — it landed on disk by another
        // path (a disk-scan flipped Downloaded, a later attempt, manual placement) or the chapter was
        // deleted. Such a job is a zombie: retention keeps NeedsAttention forever and its dedup key blocks
        // re-enqueue, so it both pins the series to "needs attention" and silently suppresses a legitimate
        // retry. A chapter that is *still* missing keeps its parked job — that is a real failure awaiting the
        // user, not a zombie (#31: no blind auto-retry).
        int retired = 0;
        foreach (Job stale in (await store.GetAllAsync(ct))
                     .Where(j => j.Type == DownloadChapterHandler.Type && j.Status == JobStatus.NeedsAttention
                                 && j.DedupKey is { } d && !wantedDedupKeys.Contains(d)))
        {
            stale.Status = JobStatus.Cancelled;
            stale.FinishedAt = now;
            await store.UpdateAsync(stale, ct);
            retired++;
        }
        if (retired > 0)
            Log.InfoFormat("Retired {0} stale download job(s) whose chapters are no longer missing.", retired);

        var torrentSourceNames = connectors
            .Where(c => c.Kind == Sources.AcquisitionKind.Torrent)
            .Select(c => c.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        int enqueued = 0;
        foreach (SourceId<Chapter> chapterSourceId in missing.Where(m => !torrentSourceNames.Contains(m.SeriesSourceName)))
        {
            await EnqueueAsync(store, chapterSourceId, now, settings.DownloadMaxAttempts, ct);
            enqueued++;
        }
        return enqueued;
    }
}
