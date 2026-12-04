using API.Chapters.Acquisition;
using API.Jobs;
using API.Schema.JobsContext;
using API.Schema.SeriesContext;
using API.Sources;
using API.Torrents;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace API.Tests.Unit.Torrents;

/// <summary>
/// The torrent half of the download reconciler: it enqueues the same DownloadChapter job for every missing
/// chapter of a torrent source, but leaves a torrent that is already in the client alone, since handing it
/// over again would add a duplicate and the completion reconciler owns it from there.
/// </summary>
public class TorrentDownloadReconcilerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "kenku-tdr-" + Guid.NewGuid().ToString("N"));
    private readonly KenkuSettings _settings = new() { AppData = "/tmp", DownloadMaxAttempts = 5 };
    private readonly Mock<IDownloadClient> _client = new();
    private readonly InMemoryJobStore _store = new();

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    private async Task<(SeriesContext ctx, Series series)> SeedChapter(string sourceName = "TorrentSource", string number = "1")
    {
        var ctx = new SeriesContext(new DbContextOptionsBuilder<SeriesContext>()
            .UseInMemoryDatabase("tdr-" + Guid.NewGuid().ToString("N")).Options);
        var library = new FileLibrary(_root, "Lib");
        var series = new Series("Test Series", "", "u", SeriesReleaseStatus.Continuing, [], [], [], [], library);
        var chapter = new Chapter(series, number, null, null);
        ctx.Series.Add(series);
        ctx.Chapters.Add(chapter);
        ctx.ChapterSourceIds.Add(new SourceId<Chapter>(chapter, sourceName, $"site{number}", $"url{number}", true));
        await ctx.SaveChangesAsync();
        return (ctx, series);
    }

    private TorrentDownloadReconciler Reconciler(SeriesContext ctx, AcquisitionKind kind = AcquisitionKind.Torrent) =>
        new(ctx, _store, new FakeClock(DateTime.UtcNow), [new FakeSeriesSource("TorrentSource", _settings, kind)], _settings, _client.Object);

    [Fact]
    public async Task Scan_EnqueuesADownloadJobForAMissingTorrentChapter_KeyedOnTheSeriesAndWithTheAttemptBudget()
    {
        var (ctx, series) = await SeedChapter();

        int enqueued = await Reconciler(ctx).ReconcileAsync(default);

        Assert.Equal(1, enqueued);
        Job job = Assert.Single(await _store.GetAllAsync());
        Assert.Equal(DownloadChapterHandler.Type, job.Type);
        Assert.Equal(series.Key, job.ResourceKey);
        Assert.Equal(5, job.MaxAttempts);
        Assert.Equal(DownloadReconciler.DedupKey((await ctx.ChapterSourceIds.SingleAsync()).Key), job.DedupKey);
    }

    [Fact]
    public async Task Scan_IsDeduped_SoAChapterIsNeverQueuedTwice()
    {
        var (ctx, _) = await SeedChapter();

        await Reconciler(ctx).ReconcileAsync(default);
        await Reconciler(ctx).ReconcileAsync(default);

        Assert.Single(await _store.GetAllAsync());
    }

    [Fact]
    public async Task Scan_LeavesChaptersOfOtherSourceKindsToTheGenericReconciler()
    {
        var (ctx, _) = await SeedChapter();

        int enqueued = await Reconciler(ctx, AcquisitionKind.ImageList).ReconcileAsync(default);

        Assert.Equal(0, enqueued);
        Assert.Empty(await _store.GetAllAsync());
    }

    [Fact]
    public async Task Scan_OnlyEnqueuesTheChaptersOfTorrentSources_WhenSeveralSourcesServeTheSeries()
    {
        var (ctx, series) = await SeedChapter();
        var scraped = new Chapter(series, "2", null, null);
        ctx.Chapters.Add(scraped);
        ctx.ChapterSourceIds.Add(new SourceId<Chapter>(scraped, "Scraper", "site2", "url2", true));
        await ctx.SaveChangesAsync();
        IEnumerable<SeriesSource> sources =
            [new FakeSeriesSource("TorrentSource", _settings, AcquisitionKind.Torrent), new FakeSeriesSource("Scraper", _settings)];

        int enqueued = await new TorrentDownloadReconciler(ctx, _store, new FakeClock(DateTime.UtcNow), sources, _settings, _client.Object)
            .ReconcileAsync(default);

        Assert.Equal(1, enqueued);
        Assert.Equal(DownloadReconciler.DedupKey((await ctx.ChapterSourceIds.SingleAsync(i => i.SeriesSourceName == "TorrentSource")).Key),
            Assert.Single(await _store.GetAllAsync()).DedupKey);
    }

    [Theory]
    [MemberData(nameof(InFlightStatuses))]
    public async Task Scan_SkipsTorrentChaptersAlreadyInFlightAtTheClient(DownloadStatus status)
    {
        var (ctx, _) = await SeedChapter();
        _client.Setup(c => c.GetStatus(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(status);

        int enqueued = await Reconciler(ctx).ReconcileAsync(default);

        Assert.Equal(0, enqueued);
        Assert.Empty(await _store.GetAllAsync());
    }

    public static TheoryData<DownloadStatus> InFlightStatuses() => new()
    {
        new DownloadStatus.Downloading(0.5),
        new DownloadStatus.Completed("/downloads/x")
    };

    [Fact]
    public async Task Scan_EnqueuesWhenTheClientHasNoSuchTorrent()
    {
        var (ctx, _) = await SeedChapter();
        _client.Setup(c => c.GetStatus(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync((DownloadStatus?)null);

        int enqueued = await Reconciler(ctx).ReconcileAsync(default);

        Assert.Equal(1, enqueued);
    }

    [Fact]
    public async Task Scan_StillEnqueues_WhenTheClientIsUnreachable()
    {
        var (ctx, _) = await SeedChapter();
        _client.Setup(c => c.GetStatus(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("connection refused"));

        int enqueued = await Reconciler(ctx).ReconcileAsync(default);

        Assert.Equal(1, enqueued);
    }
}
