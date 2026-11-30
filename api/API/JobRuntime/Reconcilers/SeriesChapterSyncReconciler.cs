using API.JobRuntime.Interfaces;
using API.JobRuntime.Handlers;
using API.Schema.JobsContext;
using API.Schema.SeriesContext;
using Microsoft.EntityFrameworkCore;

namespace API.JobRuntime.Reconcilers;

/// <summary>
/// Periodically enqueues a <see cref="SyncSeriesChaptersHandler"/> job for every tracked series, to pull
/// in newly-released chapters. Replaces <c>CheckForNewChaptersWorker</c>; deduped per series-connector so
/// ticks coalesce.
/// </summary>
public class SeriesChapterSyncReconciler(SeriesContext series, IJobStore store, KenkuSettings settings, IClock clock)
    : IReconciler
{
    public static string DedupKey(string sourceIdKey) => $"sync-chapters:{sourceIdKey}";

    /// <summary>The enqueued syncs are spread over this window so a tick doesn't fire every source's
    /// request at the same instant (gentler on the sources, less thundering-herd on the dispatcher).</summary>
    private static readonly TimeSpan StaggerWindow = TimeSpan.FromMinutes(10);

    /// <summary>Enqueues a sync job for each tracked series-connector, deduped, keyed on the series.
    /// A job parked in NeedsAttention from a past (often transient) upstream failure is retried rather
    /// than left wedged — otherwise the dedup would coalesce onto it and the series never re-syncs.</summary>
    public async Task<int> ReconcileAsync(CancellationToken ct)
    {
        DateTime now = clock.UtcNow;
        // Only sync series that aren't "done": still publishing, OR not yet fully downloaded. A finished
        // (Completed/Cancelled) series whose wanted chapters are all on disk will never yield anything
        // new, so re-syncing it every tick is wasted connector load — the dominant cost at library scale.
        HashSet<string> syncableSeries = (await series.Series
            .Where(s => (s.ReleaseStatus != SeriesReleaseStatus.Completed && s.ReleaseStatus != SeriesReleaseStatus.Cancelled)
                || s.Chapters.Any(c => !(c.Downloaded || c.IsBundled) && c.SourceIds.Any(sid => sid.UseForDownload)))
            .Select(s => s.Key)
            .ToListAsync(ct)).ToHashSet();

        List<SourceId<Series>> tracked = (await series.SeriesSourceIds
            .Where(id => id.UseForDownload)
            .ToListAsync(ct))
            .Where(id => syncableSeries.Contains(id.ObjId))
            .ToList();

        TimeSpan stride = tracked.Count > 1 ? StaggerWindow / (tracked.Count - 1) : TimeSpan.Zero;

        for (int i = 0; i < tracked.Count; i++)
        {
            SourceId<Series> mangaConnectorId = tracked[i];
            DateTime due = now + stride * i;

            await store.EnqueueAsync(new Job(SyncSeriesChaptersHandler.Type,
                SyncSeriesChaptersHandler.PayloadFor(mangaConnectorId.Key, settings.DownloadLanguage), due,
                resourceKey: mangaConnectorId.ObjId, dedupKey: DedupKey(mangaConnectorId.Key)), ct,
                retryIfNeedsAttention: true);
        }

        return tracked.Count;
    }
}
