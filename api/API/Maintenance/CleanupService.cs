using API.Schema.JobsContext;
using API.Schema.NotificationsContext;
using API.Schema.SeriesContext;
using API;
using API.Sources;
using log4net;
using Microsoft.EntityFrameworkCore;

namespace API.Maintenance;

/// <summary>What a Cleanup job targets.</summary>
public enum CleanupKind
{
    /// <summary>Delete already-sent notifications.</summary>
    OldNotifications,
    /// <summary>Delete cover-cache files no series references.</summary>
    SeriesCovers,
    /// <summary>Delete source-ids whose connector no longer exists (orphans).</summary>
    OrphanSourceIds,
    /// <summary>Delete library archive files not tracked as downloaded chapters or volume bundles.</summary>
    OrphanedFiles,
    /// <summary>Delete completed (Succeeded/Cancelled) jobs older than the retention window.</summary>
    CompletedJobs
}

/// <summary>
/// The parameterized cleanup domain logic, shared by the Cleanup job handler (and previously the
/// RemoveOldNotifications / CleanupSeriesCovers / CleanupSourceIdsWithoutSource workers). Each routine is
/// idempotent: a re-run removes zero new items.
/// </summary>
public class CleanupService
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(CleanupService));

    public async Task RemoveOldNotificationsAsync(NotificationsContext context, CancellationToken ct)
    {
        Log.Debug("Removing old notifications...");
        int removed = await context.Notifications.Where(n => n.IsSent).ExecuteDeleteAsync(ct);
        Log.DebugFormat("Removed {0} old notifications...", removed);
        if (await context.Sync(ct, typeof(CleanupService), nameof(RemoveOldNotificationsAsync)) is { success: false } e)
            Log.ErrorFormat("Failed to save database changes: {0}", e.exceptionMessage);
    }

    /// <summary>Prunes completed (Succeeded/Cancelled) jobs whose FinishedAt is older than the retention
    /// window — they are history nobody revisits. Failed/NeedsAttention are kept regardless of age so they
    /// stay visible for action.</summary>
    public async Task CleanupCompletedJobsAsync(JobsContext context, DateTime now, TimeSpan retention, CancellationToken ct)
    {
        DateTime cutoff = now - retention;
        int removed = await context.JobQueue
            .Where(j => (j.Status == JobStatus.Succeeded || j.Status == JobStatus.Cancelled)
                        && j.FinishedAt != null && j.FinishedAt < cutoff)
            .ExecuteDeleteAsync(ct);
        Log.DebugFormat("Removed {0} completed jobs finished before {1:o}.", removed, cutoff);
    }
}
