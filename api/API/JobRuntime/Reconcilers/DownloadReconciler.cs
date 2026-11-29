using API.DownloadClients.Interfaces;
using API.JobRuntime.Interfaces;
using API.JobRuntime.Handlers;
using API.Connectors;
using API.Schema.JobsContext;
using API.Schema.SeriesContext;
using API.Services;
using log4net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace API.JobRuntime.Reconcilers;

/// <summary>
/// Periodically enqueues a <see cref="DownloadChapterHandler"/> job for every chapter wanted but not yet
/// downloaded. Replaces <c>StartNewChapterDownloadsWorker</c>: dedup (per chapter source-id) stops a
/// chapter being queued twice, the resource key (the series) gives per-series fairness so one big series
/// can't hog the pool (AF2c), and overall throughput is bounded by the dispatcher's caps + the per-host
/// rate limiter — no more blind re-queue loop (#31).
/// </summary>
public class DownloadReconciler(IServiceScopeFactory scopeFactory, IClock clock, IConfiguration configuration)
    : Reconciler(scopeFactory, configuration)
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(DownloadReconciler));
    protected override TimeSpan Interval => TimeSpan.FromSeconds(10);

    public static string DedupKey(string sourceIdKey) => $"download:{sourceIdKey}";

    protected override Task TickAsync(IServiceProvider scope, CancellationToken ct) =>
        ScanAndEnqueueAsync(
            scope.GetRequiredService<SeriesContext>(),
            scope.GetRequiredService<IJobStore>(),
            clock.UtcNow,
            scope.GetService<IDownloadClient>(),
            scope.GetServices<SeriesSource>(),
            scope.GetRequiredService<KenkuSettings>().DownloadMaxAttempts,
            ct);

    /// <summary>
    /// Enqueues a download job for each missing chapter, deduped per source-id, keyed on its series.
    /// Torrent-kind chapters whose torrent is already in the download client are skipped — they are not
    /// missing, they are in flight, and <see cref="TorrentCompletionReconciler"/> owns their completion.
    /// Each job carries the user-configured retry budget (<paramref name="maxAttempts"/>).
    /// </summary>
    public static async Task<int> ScanAndEnqueueAsync(SeriesContext series, IJobStore store, DateTime now,
        IDownloadClient? downloadClient, IEnumerable<SeriesSource> connectors, int maxAttempts, CancellationToken ct)
    {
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
            .Where(c => c.Kind == Acquirers.AcquisitionKind.Torrent)
            .Select(c => c.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        int enqueued = 0;
        foreach (SourceId<Chapter> chapterSourceId in missing)
        {
            if (downloadClient is not null && await TorrentInFlight(chapterSourceId))
                continue;

            await store.EnqueueAsync(new Job(DownloadChapterHandler.Type,
                DownloadChapterHandler.PayloadFor(chapterSourceId.Key), now,
                resourceKey: chapterSourceId.Obj.ParentSeriesId, dedupKey: DedupKey(chapterSourceId.Key),
                maxAttempts: maxAttempts), ct);
            enqueued++;
        }
        return enqueued;

        async Task<bool> TorrentInFlight(SourceId<Chapter> chId)
        {
            if (!torrentSourceNames.Contains(chId.SeriesSourceName))
                return false;
            try
            {
                return await downloadClient.GetStatus(chId.Key, ct) is DownloadStatus.Downloading or DownloadStatus.Completed;
            }
            catch (Exception e)
            {
                // Client unreachable: enqueue anyway — the download job surfaces the error, bounded.
                Log.Warn($"Could not query download client for {chId.Key}: {e.Message}");
                return false;
            }
        }
    }
}
