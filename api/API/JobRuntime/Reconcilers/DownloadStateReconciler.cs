using API.JobRuntime.Interfaces;
using API.JobRuntime.Handlers;
using API.Schema.JobsContext;

namespace API.JobRuntime.Reconcilers;

/// <summary>
/// Periodically (and once at startup) enqueues a single <see cref="VerifyDownloadStateHandler"/> job to
/// reconcile the Downloaded flags with disk. Replaces the UpdateChaptersDownloaded worker; registered only
/// when <see cref="Constants.UpdateChaptersDownloadedBeforeStarting"/> is set, and deduped to one outstanding job.
/// </summary>
public class DownloadStateReconciler(IJobStore store, IClock clock) : IReconciler
{
    public const string DedupKey = "verify-download-state";

    /// <summary>Enqueues the single deduped verify-download-state job.</summary>
    public async Task<int> ReconcileAsync(CancellationToken ct)
    {
        await store.EnqueueAsync(new Job(VerifyDownloadStateHandler.Type, VerifyDownloadStateHandler.Payload(), clock.UtcNow,
            dedupKey: DedupKey), ct);
        return 1;
    }
}
