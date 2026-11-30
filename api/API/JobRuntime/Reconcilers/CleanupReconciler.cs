using API.JobRuntime.Interfaces;
using API.JobRuntime.Handlers;
using API.Schema.JobsContext;
using API.Services;

namespace API.JobRuntime.Reconcilers;

/// <summary>
/// Periodically enqueues the parameterized <see cref="CleanupHandler"/> jobs (old notifications, stale
/// cover cache, orphaned source-ids). Replaces the individual cleanup workers; deduped per kind.
/// </summary>
public class CleanupReconciler(IJobStore store, IClock clock) : IReconciler
{
    public static string DedupKey(CleanupKind kind) => $"cleanup:{kind}";

    /// <summary>Enqueues one (deduped) Cleanup job per kind.</summary>
    public async Task<int> ReconcileAsync(CancellationToken ct)
    {
        CleanupKind[] kinds = Enum.GetValues<CleanupKind>();
        foreach (CleanupKind kind in kinds)
        {
            // Orphaned-file deletion is destructive, so the scheduled run is report-only (dry-run);
            // actual deletion is requested explicitly via POST /v2/Maintenance/CleanupOrphanedFiles.
            string payload = kind == CleanupKind.OrphanedFiles
                ? CleanupHandler.PayloadFor(kind, dryRun: true)
                : CleanupHandler.PayloadFor(kind);
            await store.EnqueueAsync(new Job(CleanupHandler.Type, payload, clock.UtcNow, dedupKey: DedupKey(kind)), ct);
        }
        return kinds.Length;
    }
}
