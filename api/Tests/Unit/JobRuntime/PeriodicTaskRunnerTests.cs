using System.Collections.Concurrent;
using API.JobRuntime.Interfaces;
using API.JobRuntime.Reconcilers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace API.Tests.Unit.JobRuntime;

/// <summary>The one hosted service that runs every reconciler and schedule.</summary>
public class PeriodicTaskRunnerTests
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

    private static async Task RunUntil(Func<bool> done, IConfiguration? configuration, TimeSpan? timeout, params PeriodicTask[] tasks)
    {
        ServiceCollection services = new();
        services.AddScoped<ScopeMarker>();
        services.AddSingleton(configuration ?? new ConfigurationBuilder().Build());
        foreach (PeriodicTask task in tasks)
            services.AddSingleton(task);
        services.AddHostedService<PeriodicTaskRunner>();
        await using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });

        IHostedService runner = Assert.Single(provider.GetServices<IHostedService>());
        await runner.StartAsync(default);
        try
        {
            using CancellationTokenSource giveUp = new(timeout ?? TimeSpan.FromSeconds(10));
            while (!done())
                await Task.Delay(10, giveUp.Token);
        }
        finally
        {
            await runner.StopAsync(default);
        }
    }

    private static PeriodicTask Every10ms(string name, Func<IServiceProvider, CancellationToken, Task> tick) =>
        new(name, TimeSpan.FromMilliseconds(10), tick);

    [Fact]
    public async Task EachTick_RunsInAFreshScope()
    {
        ConcurrentBag<ScopeMarker> seen = [];

        await RunUntil(() => seen.Count >= 2, null, null,
            Every10ms("a", (scope, _) => { seen.Add(scope.GetRequiredService<ScopeMarker>()); return Task.CompletedTask; }));

        Assert.Equal(seen.Count, seen.Distinct().Count());
    }

    [Fact]
    public async Task EveryTaskRuns_AndOneFailingTaskNeitherStopsItselfNorTheOthers()
    {
        int failing = 0, healthy = 0;

        await RunUntil(() => failing >= 2 && healthy >= 2, null, null,
            Every10ms("failing", (_, _) => { Interlocked.Increment(ref failing); throw new InvalidOperationException("tick failed"); }),
            Every10ms("healthy", (_, _) => { Interlocked.Increment(ref healthy); return Task.CompletedTask; }));
    }

    [Fact]
    public async Task UnderTest_WithRunStartupOff_NothingTicks()
    {
        int calls = 0;
        var off = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Kenku:RunStartup"] = "false" }).Build();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            RunUntil(() => calls > 0, off, TimeSpan.FromMilliseconds(300),
                Every10ms("a", (_, _) => { calls++; return Task.CompletedTask; })));
    }
}
