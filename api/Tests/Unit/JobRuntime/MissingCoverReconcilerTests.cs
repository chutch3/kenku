using API.JobRuntime;
using API.JobRuntime.Handlers;
using API.JobRuntime.Interfaces;
using API.JobRuntime.Reconcilers;
using API.Schema.SeriesContext;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace API.Tests.Unit.JobRuntime;

/// <summary>A tick resolves the scoped <see cref="MissingCoverScanner"/> and runs it.</summary>
public class MissingCoverReconcilerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "kenku-cover-tick-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { /* best effort */ }
    }

    [Fact]
    public async Task ATick_EnqueuesTheMissingCover()
    {
        string db = "cover-tick-" + Guid.NewGuid().ToString("N");
        var store = new InMemoryJobStore();
        ServiceCollection services = new();
        services.AddDbContext<SeriesContext>(o => o.UseInMemoryDatabase(db));
        services.AddSingleton<IJobStore>(store);
        services.AddSingleton(new KenkuSettings { AppData = _root });
        services.AddSingleton<IClock>(new FakeClock());
        services.AddScoped<MissingCoverScanner>();
        await using ServiceProvider provider = services.BuildServiceProvider();

        using (IServiceScope seed = provider.CreateScope())
        {
            var ctx = seed.ServiceProvider.GetRequiredService<SeriesContext>();
            var manga = new Series("Test Series", "", "u", SeriesReleaseStatus.Continuing, [], [], [], [], new FileLibrary(_root, "Lib"));
            ctx.Series.Add(manga);
            ctx.SeriesSourceIds.Add(new SourceId<Series>(manga, "MangaDex", "id1", "url1", true));
            await ctx.SaveChangesAsync();
        }

        var reconciler = new MissingCoverReconciler(provider.GetRequiredService<IServiceScopeFactory>(),
            new ConfigurationBuilder().Build());
        await reconciler.StartAsync(default);
        try
        {
            using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));
            while ((await store.GetAllAsync()).Count == 0)
                await Task.Delay(20, timeout.Token);
        }
        finally
        {
            await reconciler.StopAsync(default);
        }

        Assert.Equal(DownloadCoverHandler.Type, Assert.Single(await store.GetAllAsync()).Type);
    }
}
