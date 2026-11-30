using API.JobRuntime.Interfaces;
using API.JobRuntime.Handlers;
using API.Schema.JobsContext;
using API.Schema.NotificationsContext;
using Microsoft.EntityFrameworkCore;

namespace API.JobRuntime.Reconcilers;

/// <summary>
/// Periodically enqueues a (deduped) <see cref="SendNotificationsHandler"/> job to flush unsent
/// notifications to connectors. Replaces the periodic SendNotificationsWorker.
/// </summary>
public class NotificationReconciler(NotificationsContext notifications, IJobStore store, IClock clock) : IReconciler
{
    public const string DedupKey = "send-notifications";

    /// <summary>Enqueues a (deduped) SendNotifications job only when notifications are actually waiting to be
    /// sent — an unconditional tick created a no-op job every interval, flooding the queue.</summary>
    public async Task<int> ReconcileAsync(CancellationToken ct)
    {
        if (!await notifications.Notifications.AnyAsync(n => !n.IsSent, ct))
            return 0;

        await store.EnqueueAsync(new Job(SendNotificationsHandler.Type, "{}", clock.UtcNow, dedupKey: DedupKey), ct);
        return 1;
    }
}
