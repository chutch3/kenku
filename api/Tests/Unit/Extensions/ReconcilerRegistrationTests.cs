using System.Collections.Concurrent;
using API.Extensions;
using API.Tests.Unit.JobRuntime;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace API.Tests.Unit.Extensions;

/// <summary><c>AddReconciler&lt;TScan&gt;(interval)</c> is the whole of a reconciler: the scoped scan plus its loop.</summary>
public class ReconcilerRegistrationTests
{
    [Fact]
    public async Task AddReconciler_RunsTheScanOnItsInterval()
    {
        ConcurrentBag<ScopedReconcilerTests.RecordingScan> runs = [];
        ServiceCollection services = new();
        services.AddSingleton(runs);
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddReconciler<ScopedReconcilerTests.RecordingScan>(TimeSpan.FromMilliseconds(10));
        await using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });

        IHostedService loop = Assert.Single(provider.GetServices<IHostedService>());
        await loop.StartAsync(default);
        try
        {
            using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));
            while (runs.Count < 2)
                await Task.Delay(10, timeout.Token);
        }
        finally
        {
            await loop.StopAsync(default);
        }
    }
}
