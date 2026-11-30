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
    public async Task AddReconciler_RegistersALoopNamedAfterTheReconciler_ThatRunsItEachTick()
    {
        ConcurrentBag<PeriodicLoopTests.RecordingReconciler> runs = [];
        ServiceCollection services = new();
        services.AddSingleton(runs);
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddReconciler<PeriodicLoopTests.RecordingReconciler>(TimeSpan.FromMinutes(5));
        await using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });

        PeriodicLoop loop = Assert.IsType<PeriodicLoop>(Assert.Single(provider.GetServices<IHostedService>()));
        await loop.TickAsync(default);
        await loop.TickAsync(default);

        Assert.Equal(nameof(PeriodicLoopTests.RecordingReconciler), loop.Name);
        Assert.Equal(TimeSpan.FromMinutes(5), loop.Interval);
        Assert.Equal(2, runs.Distinct().Count());
    }
}
