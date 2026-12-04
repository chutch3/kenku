using API.Schema.JobsContext;
using API.Discovery;
using API.Jobs;
using API.Chapters.Acquisition;
using API.Admin;
using API.Maintenance;
using Xunit;

namespace API.Tests.Unit.Admin;

public class ScheduledJobsTests
{
    private readonly InMemoryJobStore _store = new();
    private ScheduledJobs Jobs => new(_store, new FakeClock());

    private async Task Park(string type, string dedupKey)
    {
        var parked = await _store.EnqueueAsync(new Job(type, "{}", DateTime.UtcNow, dedupKey: dedupKey));
        parked.Status = JobStatus.NeedsAttention;
        parked.Attempts = 5;
        parked.Error = "boom";
        await _store.UpdateAsync(parked);
    }

    [Fact]
    public async Task RefreshDiscoveryFeed_EnqueuesOneDedupedRefresh()
    {
        await Jobs.RefreshDiscoveryFeedAsync(default);
        await Jobs.RefreshDiscoveryFeedAsync(default);

        Assert.Equal(RefreshDiscoveryFeedHandler.Type, Assert.Single(await _store.GetAllAsync()).Type);
    }

    [Fact]
    public async Task RefreshDiscoveryFeed_RetriesAParkedRefresh_SoAHardFailureCannotWedgeTheFeed()
    {
        await Park(RefreshDiscoveryFeedHandler.Type, "discovery-feed");

        await Jobs.RefreshDiscoveryFeedAsync(default);

        var job = Assert.Single(await _store.GetAllAsync());
        Assert.Equal((JobStatus.Queued, 0, (string?)null), (job.Status, job.Attempts, job.Error));
    }

    [Fact]
    public async Task Cleanup_EnqueuesOneDedupedJobPerKind_WithOrphanedFileDeletionOnlyReported()
    {
        foreach (CleanupKind kind in Enum.GetValues<CleanupKind>())
        {
            await Jobs.CleanupAsync(kind, default);
            await Jobs.CleanupAsync(kind, default);
        }

        IReadOnlyList<Job> jobs = await _store.GetAllAsync();
        Assert.Equal(Enum.GetValues<CleanupKind>().Length, jobs.Count);
        Assert.All(jobs, j => Assert.Equal(CleanupHandler.Type, j.Type));
        Assert.Contains(jobs, j => j.Payload == CleanupHandler.PayloadFor(CleanupKind.OrphanedFiles, dryRun: true));
    }

    [Fact]
    public async Task Cleanup_LeavesAParkedRunForTheUser()
    {
        await Park(CleanupHandler.Type, $"cleanup:{CleanupKind.OldNotifications}");

        await Jobs.CleanupAsync(CleanupKind.OldNotifications, default);

        Assert.Equal(JobStatus.NeedsAttention, Assert.Single(await _store.GetAllAsync()).Status);
    }

    [Fact]
    public async Task VerifyDownloadState_EnqueuesOneDedupedJob()
    {
        await Jobs.VerifyDownloadStateAsync(default);
        await Jobs.VerifyDownloadStateAsync(default);

        Assert.Equal(VerifyDownloadStateHandler.Type, Assert.Single(await _store.GetAllAsync()).Type);
    }
}
