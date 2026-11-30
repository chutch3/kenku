using API.Extensions;
using API.JobRuntime;
using API.JobRuntime.Handlers;
using API.JobRuntime.Interfaces;
using API.JobRuntime.Reconcilers;
using API.Schema.JobsContext;
using API.Services;
using API.Tests.Unit.JobRuntime;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace API.Tests.Unit.Extensions;

/// <summary>A schedule is a loop whose tick enqueues the same deduped job.</summary>
public class ScheduleRegistrationTests
{
    private readonly InMemoryJobStore _store = new();

    private ServiceProvider _provider = null!;

    private List<PeriodicTask> Tasks(Action<IServiceCollection> register)
    {
        ServiceCollection services = new();
        services.AddSingleton<IJobStore>(_store);
        services.AddSingleton<IClock>(new FakeClock());
        register(services);
        _provider = services.BuildServiceProvider();
        return _provider.GetServices<PeriodicTask>().ToList();
    }

    private async Task Tick(PeriodicTask task)
    {
        using IServiceScope scope = _provider.CreateScope();
        await task.Tick(scope.ServiceProvider, default);
    }

    private async Task<Job> Parked(string type, string dedupKey)
    {
        var parked = await _store.EnqueueAsync(new Job(type, "{}", DateTime.UtcNow, dedupKey: dedupKey));
        parked.Status = JobStatus.NeedsAttention;
        parked.Attempts = 5;
        parked.Error = "boom";
        await _store.UpdateAsync(parked);
        return parked;
    }

    [Fact]
    public async Task AddSchedule_EnqueuesTheJobEachTick_AndTheDedupKeyKeepsItToOne()
    {
        PeriodicTask loop = Assert.Single(Tasks(s => s.AddSchedule("SomeJob", TimeSpan.FromHours(2), "some-job", "{\"x\":1}")));

        await Tick(loop);
        await Tick(loop);

        var job = Assert.Single(await _store.GetAllAsync());
        Assert.Equal(("SomeJob", "{\"x\":1}", "some-job"), (job.Type, job.Payload, job.DedupKey));
        Assert.Equal(TimeSpan.FromHours(2), loop.Interval);
    }

    [Fact]
    public async Task AddSchedule_ByDefault_LeavesAParkedRunForTheUser()
    {
        await Parked("SomeJob", "some-job");
        PeriodicTask loop = Assert.Single(Tasks(s => s.AddSchedule("SomeJob", TimeSpan.FromHours(1), "some-job")));

        await Tick(loop);

        Assert.Equal(JobStatus.NeedsAttention, Assert.Single(await _store.GetAllAsync()).Status);
    }

    [Fact]
    public async Task TheDiscoveryFeedIsRefreshedHourly_AndAParkedRefreshIsRetried_SoItCannotWedgeTheFeed()
    {
        await Parked(RefreshDiscoveryFeedHandler.Type, RefreshDiscoveryFeedHandler.DedupKey);
        List<PeriodicTask> loops = Tasks(s => s.AddSchedules());
        PeriodicTask feed = Assert.Single(loops, l => l.Name == $"schedule:{RefreshDiscoveryFeedHandler.DedupKey}");

        await Tick(feed);

        Assert.Equal(TimeSpan.FromHours(1), feed.Interval);
        var job = Assert.Single(await _store.GetAllAsync());
        Assert.Equal(JobStatus.Queued, job.Status);
        Assert.Equal(0, job.Attempts);
        Assert.Null(job.Error);
    }

    [Fact]
    public async Task EveryCleanupKindRunsHourly_WithOrphanedFileDeletionOnlyReported()
    {
        List<PeriodicTask> cleanups = Tasks(s => s.AddSchedules()).Where(l => l.Name.StartsWith("schedule:cleanup:")).ToList();

        foreach (PeriodicTask cleanup in cleanups)
            await Tick(cleanup);

        Assert.All(cleanups, l => Assert.Equal(TimeSpan.FromHours(1), l.Interval));
        IReadOnlyList<Job> jobs = await _store.GetAllAsync();
        Assert.Equal(Enum.GetValues<CleanupKind>().Length, jobs.Count);
        Assert.All(jobs, j => Assert.Equal(CleanupHandler.Type, j.Type));
        Assert.Equal(CleanupHandler.PayloadFor(CleanupKind.OrphanedFiles, dryRun: true),
            Assert.Single(jobs, j => j.DedupKey == $"cleanup:{CleanupKind.OrphanedFiles}").Payload);
    }
}
