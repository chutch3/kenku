using API.JobRuntime;
using API.JobRuntime.Handlers;
using API.JobRuntime.Reconcilers;
using API.Schema.JobsContext;
using Xunit;

namespace API.Tests.Unit.JobRuntime;

/// <summary>Hourly tick that enqueues the (deduped) discovery feed refresh job.</summary>
public class DiscoveryFeedReconcilerTests
{
    [Fact]
    public async Task Tick_EnqueuesOneDedupedRefreshJob()
    {
        var store = new InMemoryJobStore();

        await new DiscoveryFeedReconciler(store, new FakeClock()).ReconcileAsync(default);
        await new DiscoveryFeedReconciler(store, new FakeClock()).ReconcileAsync(default);

        var job = Assert.Single(await store.GetAllAsync());
        Assert.Equal(RefreshDiscoveryFeedHandler.Type, job.Type);
        Assert.Equal(DiscoveryFeedReconciler.DedupKey, job.DedupKey);
    }

    [Fact]
    public async Task Tick_RetriesAParkedRefreshJob_SoAHardFailureCannotWedgeTheFeedForever()
    {
        var store = new InMemoryJobStore();
        // A prior run failed its way to NeedsAttention; dedup would otherwise coalesce onto it forever.
        var parked = await store.EnqueueAsync(new Job(RefreshDiscoveryFeedHandler.Type, "{}", DateTime.UtcNow,
            dedupKey: DiscoveryFeedReconciler.DedupKey));
        parked.Status = JobStatus.NeedsAttention;
        parked.Attempts = 5;
        parked.Error = "boom";
        parked.FailureKind = JobFailureKind.NeedsChoice;
        parked.StartedAt = DateTime.UtcNow.AddHours(-2);
        parked.FinishedAt = DateTime.UtcNow.AddHours(-1);
        parked.Progress = "page 18/20";
        await store.UpdateAsync(parked);

        await new DiscoveryFeedReconciler(store, new FakeClock()).ReconcileAsync(default);

        var job = Assert.Single(await store.GetAllAsync());
        Assert.Equal(JobStatus.Queued, job.Status);
        Assert.Equal(0, job.Attempts);
        Assert.Null(job.Error);
        Assert.Equal(JobFailureKind.None, job.FailureKind);
        Assert.Null(job.StartedAt);
        Assert.Null(job.FinishedAt);
        Assert.Null(job.Progress);
    }
}
