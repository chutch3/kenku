using API.JobRuntime.Handlers;
using API.JobRuntime.Interfaces;
using API.Schema.JobsContext;

namespace API.JobRuntime.Reconcilers;

/// <summary>
/// Hourly tick that enqueues the (deduped) <see cref="RefreshDiscoveryFeedHandler"/> job keeping the
/// Discover page's feed rails cached in the database.
/// </summary>
public class DiscoveryFeedReconciler(IJobStore store, IClock clock) : IReconciler
{
    public const string DedupKey = "discovery-feed";

    public async Task<int> ReconcileAsync(CancellationToken ct)
    {
        await store.EnqueueAsync(new Job(RefreshDiscoveryFeedHandler.Type, "{}", clock.UtcNow, dedupKey: DedupKey), ct,
            retryIfNeedsAttention: true);
        return 1;
    }
}
