using System.Net;
using API.Schema.ActionsContext;
using API.Schema.JobsContext;
using API.Schema.SeriesContext;
using API;
using API.Platform.Http;
using API.Sources;
using API.Catalog.Covers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace API.Tests.Unit.Catalog.Covers;

public class DownloadCoverHandlerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "kenku-cover-handler-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { /* best effort */ }
    }

    [Fact]
    public async Task ARefreshJob_ReResolvesTheCoverFromTheSource()
    {
        var settings = new KenkuSettings { AppData = _root };
        var http = new HttpRequester(new RateLimitHandler(settings, new FakeHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(TestImages.Jpeg()) })),
            settings, new ChallengeSolverClient(settings));
        var connector = new FakeSeriesSource("Fake", settings, httpRequester: http, seriesFromId: _ =>
        {
            var fresh = new Series("S", "", "https://new.example/cover.jpg", SeriesReleaseStatus.Continuing, [], [], [], []);
            return (fresh, new SourceId<Series>(fresh, "Fake", "site-id", "u", true));
        });

        string seriesDb = Guid.NewGuid().ToString(), actionsDb = Guid.NewGuid().ToString();
        ServiceCollection services = new();
        services.AddDbContext<SeriesContext>(o => o.UseInMemoryDatabase(seriesDb));
        services.AddDbContext<ActionsContext>(o => o.UseInMemoryDatabase(actionsDb));
        services.AddSingleton(new CoverDownloadService(new SourceRegistry([connector]), settings));
        await using ServiceProvider provider = services.BuildServiceProvider();

        string sourceKey;
        using (IServiceScope seed = provider.CreateScope())
        {
            var ctx = seed.ServiceProvider.GetRequiredService<SeriesContext>();
            var manga = new Series("S", "", "https://old.example/cover.jpg", SeriesReleaseStatus.Continuing, [], [], [], [],
                new FileLibrary(Path.Combine(_root, "lib"), "Lib"));
            var source = new SourceId<Series>(manga, "Fake", "site-id", "u", true);
            ctx.Series.Add(manga);
            ctx.SeriesSourceIds.Add(source);
            await ctx.SaveChangesAsync();
            sourceKey = source.Key;
        }

        using (IServiceScope run = provider.CreateScope())
            await ActivatorUtilities.CreateInstance<DownloadCoverHandler>(run.ServiceProvider)
                .ExecuteAsync(new Job(DownloadCoverHandler.Type, DownloadCoverHandler.PayloadFor(sourceKey, refresh: true), DateTime.UtcNow), default);

        using IServiceScope check = provider.CreateScope();
        Assert.Equal("https://new.example/cover.jpg",
            (await check.ServiceProvider.GetRequiredService<SeriesContext>().Series.SingleAsync()).CoverUrl);
    }
}
