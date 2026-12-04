using API.Schema.JobsContext;
using API.Discovery;
using API.Platform;
using API.Jobs;
using API.Chapters.Acquisition;
using API.Maintenance;

namespace API.Admin;

/// <summary>
/// Enqueues the jobs Kenku runs on a timer, each deduped so a tick (or a manual trigger) coalesces with a
/// run that is already queued. Used by the schedules registered in <c>AddSchedules</c> and by maintenance
/// endpoints that trigger the same jobs on demand.
/// </summary>
public class ScheduledJobs(IJobStore store, IClock clock)
{
    /// <summary>Retries a refresh parked in NeedsAttention, so one hard failure can't wedge the feed rails.</summary>
    public Task RefreshDiscoveryFeedAsync(CancellationToken ct) =>
        store.EnqueueAsync(new Job(RefreshDiscoveryFeedHandler.Type, "{}", clock.UtcNow, dedupKey: "discovery-feed"),
            ct, retryIfNeedsAttention: true);

    /// <summary>Orphaned-file deletion is destructive, so the scheduled run only reports; deleting is requested
    /// explicitly via <c>POST /v2/Maintenance/CleanupOrphanedFiles</c>.</summary>
    public Task CleanupAsync(CleanupKind kind, CancellationToken ct) =>
        store.EnqueueAsync(new Job(CleanupHandler.Type,
            CleanupHandler.PayloadFor(kind, dryRun: kind == CleanupKind.OrphanedFiles), clock.UtcNow,
            dedupKey: $"cleanup:{kind}"), ct);

    public Task VerifyDownloadStateAsync(CancellationToken ct) =>
        store.EnqueueAsync(new Job(VerifyDownloadStateHandler.Type, VerifyDownloadStateHandler.Payload(), clock.UtcNow,
            dedupKey: "verify-download-state"), ct);
}
