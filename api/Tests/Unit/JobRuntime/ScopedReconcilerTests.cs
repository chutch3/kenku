using System.Collections.Concurrent;
using API.JobRuntime.Interfaces;
using API.JobRuntime.Reconcilers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace API.Tests.Unit.JobRuntime;

/// <summary>Each tick resolves the scan from a fresh DI scope, so scoped dependencies never outlive a tick.</summary>
public class ScopedReconcilerTests
{
    private sealed class RecordingScan(ConcurrentBag<RecordingScan> runs) : IReconcilerScan
    {
        public Task ScanAsync(CancellationToken ct)
        {
            runs.Add(this);
            return Task.CompletedTask;
        }
    }

    private sealed class FastReconciler(IServiceScopeFactory scopeFactory, IConfiguration configuration)
        : ScopedReconciler<RecordingScan>(scopeFactory, configuration)
    {
        protected override TimeSpan Interval => TimeSpan.FromMilliseconds(10);
    }

    [Fact]
    public async Task EachTick_RunsAScanFromAFreshScope()
    {
        ConcurrentBag<RecordingScan> runs = [];
        ServiceCollection services = new();
        services.AddSingleton(runs);
        services.AddScoped<RecordingScan>();
        await using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });

        var reconciler = new FastReconciler(provider.GetRequiredService<IServiceScopeFactory>(), new ConfigurationBuilder().Build());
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
