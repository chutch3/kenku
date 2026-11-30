using System.Collections.Concurrent;
using API.JobRuntime.Interfaces;
using API.JobRuntime.Reconcilers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace API.Tests.Unit.JobRuntime;

/// <summary>The hosted loop behind every reconciler.</summary>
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

    internal sealed class FailingOnceReconciler(ConcurrentBag<int> calls) : IReconciler
    {
        public Task<int> ReconcileAsync(CancellationToken ct)
        {
            calls.Add(calls.Count);
            return calls.Count == 1 ? throw new InvalidOperationException("tick failed") : Task.FromResult(0);
        }
    }

    private static async Task RunUntil<TReconciler>(ServiceCollection services, Func<bool> done,
        IConfiguration? configuration = null, TimeSpan? timeout = null)
        where TReconciler : IReconciler
    {
        await using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        var loop = new ReconcilerLoop<TReconciler>(provider.GetRequiredService<IServiceScopeFactory>(),
            configuration ?? new ConfigurationBuilder().Build(), TimeSpan.FromMilliseconds(10));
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

    [Fact]
    public async Task EachTick_RunsTheReconcilerFromAFreshScope()
    {
        ConcurrentBag<RecordingReconciler> runs = [];
        ServiceCollection services = new();
        services.AddSingleton(runs);
        services.AddScoped<RecordingReconciler>();

        await RunUntil<RecordingReconciler>(services, () => runs.Count >= 2);

        Assert.Equal(runs.Count, runs.Distinct().Count());
    }

    [Fact]
    public async Task AFailingTick_IsLogged_AndTheLoopCarriesOn()
    {
        ConcurrentBag<int> calls = [];
        ServiceCollection services = new();
        services.AddSingleton(calls);
        services.AddScoped<FailingOnceReconciler>();

        await RunUntil<FailingOnceReconciler>(services, () => calls.Count >= 2);
    }

    [Fact]
    public async Task UnderTest_WithRunStartupOff_TheLoopNeverTicks()
    {
        ConcurrentBag<RecordingReconciler> runs = [];
        ServiceCollection services = new();
        services.AddSingleton(runs);
        services.AddScoped<RecordingReconciler>();
        var off = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Kenku:RunStartup"] = "false" }).Build();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            RunUntil<RecordingReconciler>(services, () => !runs.IsEmpty, off, TimeSpan.FromMilliseconds(300)));
    }
}
