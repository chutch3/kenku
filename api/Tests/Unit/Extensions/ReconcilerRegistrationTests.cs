using System.Collections.Concurrent;
using API.Extensions;
using API.JobRuntime.Reconcilers;
using API.Tests.Unit.JobRuntime;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace API.Tests.Unit.Extensions;

public class ReconcilerRegistrationTests
{
    [Fact]
    public async Task AddReconciler_RegistersATaskNamedAfterTheReconciler_ThatRunsItEachTick()
    {
        ConcurrentBag<PeriodicTaskRunnerTests.RecordingReconciler> runs = [];
        ServiceCollection services = new();
        services.AddSingleton(runs);
        services.AddReconciler<PeriodicTaskRunnerTests.RecordingReconciler>(TimeSpan.FromMinutes(5));
        await using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });

        PeriodicTask task = Assert.Single(provider.GetServices<PeriodicTask>());
        for (int i = 0; i < 2; i++)
        {
            using IServiceScope scope = provider.CreateScope();
            await task.Tick(scope.ServiceProvider, default);
        }

        Assert.Equal(nameof(PeriodicTaskRunnerTests.RecordingReconciler), task.Name);
        Assert.Equal(TimeSpan.FromMinutes(5), task.Interval);
        Assert.Equal(2, runs.Distinct().Count());
    }

    [Fact]
    public void ManyRegistrations_ShareOneRunner()
    {
        ServiceCollection services = new();
        services.AddReconciler<PeriodicTaskRunnerTests.RecordingReconciler>(TimeSpan.FromMinutes(5));
        services.AddSchedule("feed", TimeSpan.FromHours(1), (jobs, ct) => jobs.RefreshDiscoveryFeedAsync(ct));
        services.AddSchedule("state", TimeSpan.FromDays(1), (jobs, ct) => jobs.VerifyDownloadStateAsync(ct));

        Assert.Single(services, d => d.ServiceType == typeof(IHostedService));
        Assert.Equal(3, services.Count(d => d.ServiceType == typeof(PeriodicTask)));
    }
}
