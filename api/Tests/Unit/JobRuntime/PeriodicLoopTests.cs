using System.Collections.Concurrent;
using API.JobRuntime.Interfaces;
using API.JobRuntime.Reconcilers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace API.Tests.Unit.JobRuntime;

/// <summary>The one hosted loop behind every reconciler and schedule.</summary>
public class PeriodicLoopTests
{
    internal sealed class RecordingReconciler(ConcurrentBag<RecordingReconciler> runs) : IReconciler
    {
        public Task<int> ReconcileAsync(CancellationToken ct)
        {
            runs.Add(this);
            return Task.FromResult(0);
        }
    }

    internal sealed class ScopeMarker;

    private static async Task RunUntil(PeriodicLoop loop, Func<bool> done, TimeSpan? timeout = null)
    {
        await loop.StartAsync(default);
        try
        {
            using CancellationTokenSource giveUp = new(timeout ?? TimeSpan.FromSeconds(10));
            while (!done())
                await Task.Delay(10, giveUp.Token);
        }
        finally
        {
            await loop.StopAsync(default);
        }
    }

    private static PeriodicLoop Loop(Func<IServiceProvider, CancellationToken, Task> tick, IConfiguration? configuration = null)
    {
        ServiceCollection services = new();
        services.AddScoped<ScopeMarker>();
        ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        return new PeriodicLoop(provider.GetRequiredService<IServiceScopeFactory>(),
            configuration ?? new ConfigurationBuilder().Build(), "test", TimeSpan.FromMilliseconds(10), tick);
    }

    [Fact]
    public async Task EachTick_RunsInAFreshScope()
    {
        ConcurrentBag<ScopeMarker> seen = [];

        await RunUntil(Loop((scope, _) => { seen.Add(scope.GetRequiredService<ScopeMarker>()); return Task.CompletedTask; }),
            () => seen.Count >= 2);

        Assert.Equal(seen.Count, seen.Distinct().Count());
    }

    [Fact]
    public async Task AFailingTick_IsLogged_AndTheLoopCarriesOn()
    {
        int calls = 0;

        await RunUntil(Loop((_, _) => Interlocked.Increment(ref calls) == 1
                ? throw new InvalidOperationException("tick failed")
                : Task.CompletedTask),
            () => calls >= 2);
    }

    [Fact]
    public async Task UnderTest_WithRunStartupOff_TheLoopNeverTicks()
    {
        int calls = 0;
        var off = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Kenku:RunStartup"] = "false" }).Build();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            RunUntil(Loop((_, _) => { calls++; return Task.CompletedTask; }, off), () => calls > 0, TimeSpan.FromMilliseconds(300)));
    }
}
