using System.Collections.Concurrent;
using API.JobRuntime.Interfaces;
using API.JobRuntime.Reconcilers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace API.Tests.Unit.JobRuntime;

/// <summary>Each tick resolves the scan from a fresh DI scope, so scoped dependencies never outlive a tick.</summary>
public class ReconcilerLoopTests
{
    internal sealed class RecordingReconciler(ConcurrentBag<RecordingReconciler> runs) : IReconciler
    {
        public Task<int> ReconcileAsync(CancellationToken ct)
        {
            runs.Add(this);
            return Task.FromResult(0);
        }
    }

    [Fact]
    public async Task EachTick_RunsAScanFromAFreshScope()
    {
        ConcurrentBag<RecordingReconciler> runs = [];
        ServiceCollection services = new();
        services.AddSingleton(runs);
        services.AddScoped<RecordingReconciler>();
        await using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });

        var reconciler = new ReconcilerLoop<RecordingReconciler>(provider.GetRequiredService<IServiceScopeFactory>(),
            new ConfigurationBuilder().Build(), TimeSpan.FromMilliseconds(10));
        await reconciler.StartAsync(default);
        try
        {
            using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));
            while (runs.Count < 2)
                await Task.Delay(10, timeout.Token);
        }
        finally
        {
            await reconciler.StopAsync(default);
        }

        Assert.Equal(runs.Count, runs.Distinct().Count());
    }
}
