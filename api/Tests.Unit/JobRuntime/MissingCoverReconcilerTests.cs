using API.JobRuntime.Reconcilers;
using API.JobRuntime;
using API.JobRuntime.Handlers;
using API.Schema.SeriesContext;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace API.Tests.Unit.JobRuntime;

/// <summary>
/// Covers are fetched once: the reconciler only enqueues a DownloadCover job for a series whose cover
/// is not in the cache, one job per series however many sources it has.
/// </summary>
public class MissingCoverReconcilerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "kenku-cover-rec-" + Guid.NewGuid().ToString("N"));
    private KenkuSettings Settings => new() { AppData = _root };
    private string CoverCache => Settings.CoverImageCacheOriginal;

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { /* best effort */ }
    }

    private SeriesContext NewContext() =>
        new(new DbContextOptionsBuilder<SeriesContext>()
            .UseInMemoryDatabase("cover-rec-" + Guid.NewGuid().ToString("N")).Options);

    private async Task<(SeriesContext ctx, Series manga)> SeedSeries(string coverUrl = "u")
    {
        var ctx = NewContext();
        var library = new FileLibrary(_root, "Lib");
        ctx.FileLibraries.Add(library);
        var manga = new Series("Test Series", "", coverUrl, SeriesReleaseStatus.Continuing, [], [], [], [], library);
        ctx.Series.Add(manga);
        await ctx.SaveChangesAsync();
        return (ctx, manga);
    }

    private Task<int> Scan(SeriesContext ctx, InMemoryJobStore store) =>
        new MissingCoverReconciler(ctx, store, Settings, new FakeClock()).ReconcileAsync(default);

    [Fact]
    public async Task Scan_EnqueuesOneCoverJob_ForASeriesWithNoCachedCover()
    {
        var (ctx, manga) = await SeedSeries();
        ctx.SeriesSourceIds.Add(new SourceId<Series>(manga, "MangaDex", "id1", "url1", true));
        ctx.SeriesSourceIds.Add(new SourceId<Series>(manga, "WeebCentral", "id2", "url2", true));
        await ctx.SaveChangesAsync();

        var store = new InMemoryJobStore();
        await Scan(ctx, store);

        var job = Assert.Single(await store.GetAllAsync());
        Assert.Equal(DownloadCoverHandler.Type, job.Type);
    }

    [Fact]
    public async Task Scan_SkipsASeriesWhoseCoverIsCached()
    {
        var (ctx, manga) = await SeedSeries();
        ctx.SeriesSourceIds.Add(new SourceId<Series>(manga, "MangaDex", "id1", "url1", true));
        manga.CoverFileNameInCache = "cover.jpg";
        await ctx.SaveChangesAsync();
        Directory.CreateDirectory(CoverCache);
        await File.WriteAllBytesAsync(Path.Combine(CoverCache, "cover.jpg"), [1]);

        var store = new InMemoryJobStore();
        await Scan(ctx, store);

        Assert.Empty(await store.GetAllAsync());
    }

    [Fact]
    public async Task Scan_EnqueuesWhenTheCachedFileIsGone()
    {
        var (ctx, manga) = await SeedSeries();
        ctx.SeriesSourceIds.Add(new SourceId<Series>(manga, "MangaDex", "id1", "url1", true));
        manga.CoverFileNameInCache = "cover.jpg";
        await ctx.SaveChangesAsync();

        var store = new InMemoryJobStore();
        await Scan(ctx, store);

        Assert.Single(await store.GetAllAsync());
    }

    [Fact]
    public async Task Scan_SkipsSourcesNotMarkedForDownload()
    {
        var (ctx, manga) = await SeedSeries();
        ctx.SeriesSourceIds.Add(new SourceId<Series>(manga, "MangaDex", "id1", "url1", false));
        await ctx.SaveChangesAsync();

        var store = new InMemoryJobStore();
        await Scan(ctx, store);

        Assert.Empty(await store.GetAllAsync());
    }

    [Fact]
    public async Task Scan_SkipsSourcesWhoseSeriesHasNoCoverUrl()
    {
        // Indexer/torrent-sourced series have no cover URL — enqueuing would only create doomed jobs.
        var (ctx, manga) = await SeedSeries(coverUrl: "");
        ctx.SeriesSourceIds.Add(new SourceId<Series>(manga, "Indexers", "id1", "url1", true));
        await ctx.SaveChangesAsync();

        var store = new InMemoryJobStore();
        await Scan(ctx, store);

        Assert.Empty(await store.GetAllAsync());
    }

    [Fact]
    public async Task Scan_IsDedupedPerSeries_SoTicksDoNotPileUp()
    {
        var (ctx, manga) = await SeedSeries();
        ctx.SeriesSourceIds.Add(new SourceId<Series>(manga, "MangaDex", "id1", "url1", true));
        await ctx.SaveChangesAsync();

        var store = new InMemoryJobStore();
        await Scan(ctx, store);
        await Scan(ctx, store);

        Assert.Single(await store.GetAllAsync());
    }
}
