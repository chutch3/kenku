using API.Extensions;
using API.JobRuntime;
using API.JobRuntime.Handlers;
using API.JobRuntime.Interfaces;
using API.JobRuntime.Reconcilers;
using API.Services;
using API.Tests.Unit.JobRuntime;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace API.Tests.Unit.Extensions;

/// <summary>A schedule is a periodic task whose tick asks <see cref="ScheduledJobs"/> to enqueue one job.</summary>
public class ScheduleRegistrationTests
{
    private readonly InMemoryJobStore _store = new();

    private (ServiceProvider provider, List<PeriodicTask> tasks) Build(Action<IServiceCollection> register)
    {
        ServiceCollection services = new();
        services.AddSingleton<IJobStore>(_store);
        services.AddSingleton<IClock>(new FakeClock());
        register(services);
        ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        return (provider, provider.GetServices<PeriodicTask>().ToList());
    }

    [Fact]
    public async Task AddSchedule_RegistersANamedTask_WhoseTickRunsTheEnqueueThroughScheduledJobs()
    {
        var (provider, tasks) = Build(s => s.AddSchedule("feed", TimeSpan.FromHours(2), (jobs, ct) => jobs.RefreshDiscoveryFeedAsync(ct)));
        PeriodicTask task = Assert.Single(tasks);

        using (IServiceScope scope = provider.CreateScope())
            await task.Tick(scope.ServiceProvider, default);

        Assert.Equal(("schedule:feed", TimeSpan.FromHours(2)), (task.Name, task.Interval));
        Assert.Equal(RefreshDiscoveryFeedHandler.Type, Assert.Single(await _store.GetAllAsync()).Type);
    }

    [Fact]
    public async Task AddSchedules_RefreshesTheFeedAndRunsEveryCleanupKindHourly()
    {
        var (provider, tasks) = Build(s => s.AddSchedules());

        foreach (PeriodicTask task in tasks)
        {
            using IServiceScope scope = provider.CreateScope();
            await task.Tick(scope.ServiceProvider, default);
        }

        var types = (await _store.GetAllAsync()).Select(j => j.Type).ToList();
        Assert.Equal(1, types.Count(t => t == RefreshDiscoveryFeedHandler.Type));
        Assert.Equal(Enum.GetValues<CleanupKind>().Length, types.Count(t => t == CleanupHandler.Type));
        Assert.All(tasks.Where(t => t.Name != "schedule:verify-download-state"), t => Assert.Equal(TimeSpan.FromHours(1), t.Interval));
    }
}
