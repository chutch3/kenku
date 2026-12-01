using API.DownloadClients.Interfaces;
using API.JobRuntime.Reconcilers;
using API;
using API.Acquirers;
using API.DownloadClients;
using API.JobRuntime;
using API.JobRuntime.Handlers;
using API.Connectors;
using API.Schema.SeriesContext;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace API.Tests.Unit.JobRuntime;

/// <summary>
/// The reconciler that replaced the polling half of TorrentCompletionWorker: it enqueues a FinalizeTorrent
/// job for each completed torrent-kind chapter, deduped per source, and enqueues nothing while a torrent
/// is still downloading.
/// </summary>
public class TorrentCompletionReconcilerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "kenku-tor-rec-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { /* best effort */ }
    }

    private sealed class FakeTorrentSource(KenkuSettings s) : SeriesSource("FakeTorrent", ["en"], ["fake.test"], "i", s)
    {
        public override AcquisitionKind Kind => AcquisitionKind.Torrent;
        public override Task<(Series, SourceId<Series>)[]> SearchSeries(string q) => throw new NotSupportedException();
        public override Task<(Series, SourceId<Series>)?> GetSeriesFromUrl(string u) => throw new NotSupportedException();
        public override Task<(Series, SourceId<Series>)?> GetSeriesFromId(string i) => throw new NotSupportedException();
        public override Task<(Chapter, SourceId<Chapter>)[]> GetChapters(SourceId<Series> m, string? l = null) => throw new NotSupportedException();
        internal override Task<string[]> GetChapterImageUrls(SourceId<Chapter> c) => throw new NotSupportedException();
    }

    private SeriesContext NewContext() =>
        new(new DbContextOptionsBuilder<SeriesContext>()
            .UseInMemoryDatabase("tor-rec-" + Guid.NewGuid().ToString("N")).Options);

    private async Task<(SeriesContext ctx, SourceId<Chapter> chId)> SeedTorrentChapter()
    {
        var ctx = NewContext();
        var library = new FileLibrary(_root, "Lib");
        ctx.FileLibraries.Add(library);
        var series = new Series("Saga", "d", "c", SeriesReleaseStatus.Continuing, [], [], [], [], library);
        ctx.Series.Add(series);
        var chapter = new Chapter(series, "60", null, null);
        ctx.Chapters.Add(chapter);
        var chId = new SourceId<Chapter>(chapter, "FakeTorrent", "60", "magnet:?xt=urn:btih:abc", true);
        ctx.ChapterSourceIds.Add(chId);
        await ctx.SaveChangesAsync();
        return (ctx, chId);
    }

    private FakeTorrentSource[] Connectors => [new FakeTorrentSource(new KenkuSettings { AppData = _root })];

    /// <summary>A client mock holding no torrents beyond what a test sets up explicitly.</summary>
    private static Mock<IDownloadClient> NewTorrentClient()
    {
        var torrent = new Mock<IDownloadClient>();
        torrent.Setup(t => t.List(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        return torrent;
    }

    [Fact]
    public async Task Scan_EnqueuesAFinalizePackJob_ForACompletedPackTorrent()
    {
        var (ctx, _) = await SeedTorrentChapter();
        string tag = PackTag.For("series-key-1", "magnet:?xt=urn:btih:pack");
        var torrent = NewTorrentClient();
        torrent.Setup(t => t.List(It.IsAny<CancellationToken>())).ReturnsAsync(
        [
            new DownloadEntry(tag, "Saga 001-066", new DownloadStatus.Completed("/d/pack"), 1.0, 3),
            new DownloadEntry("chap-x", "Saga 060", new DownloadStatus.Downloading(0.4), 0.4, 9),
        ]);
        var store = new InMemoryJobStore();

        await new TorrentCompletionReconciler(ctx, torrent.Object, Connectors, store, new FakeClock(DateTime.UtcNow)).ReconcileAsync(default);
        await new TorrentCompletionReconciler(ctx, torrent.Object, Connectors, store, new FakeClock(DateTime.UtcNow)).ReconcileAsync(default);

        var job = Assert.Single(await store.GetAllAsync(), j => j.Type == FinalizePackHandler.Type);
        Assert.Contains("series-key-1", job.Payload);
        Assert.Contains("/d/pack", job.Payload);
    }

    [Fact]
    public async Task Scan_WhenTorrentCompleted_EnqueuesFinalizeJob()
    {
        var (ctx, chId) = await SeedTorrentChapter();
        var torrent = NewTorrentClient();
        torrent.Setup(t => t.GetStatus(chId.Key, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DownloadStatus.Completed(Path.Combine(_root, "out")));
        var store = new InMemoryJobStore();

        await new TorrentCompletionReconciler(ctx, torrent.Object, Connectors, store, new FakeClock(DateTime.UtcNow)).ReconcileAsync(default);

        var job = Assert.Single(await store.GetAllAsync());
        Assert.Equal(FinalizeTorrentHandler.Type, job.Type);
    }

    [Fact]
    public async Task Scan_WhenTorrentStillDownloading_EnqueuesNothing()
    {
        var (ctx, chId) = await SeedTorrentChapter();
        var torrent = NewTorrentClient();
        torrent.Setup(t => t.GetStatus(chId.Key, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DownloadStatus.Downloading(0.3));
        var store = new InMemoryJobStore();

        await new TorrentCompletionReconciler(ctx, torrent.Object, Connectors, store, new FakeClock(DateTime.UtcNow)).ReconcileAsync(default);

        Assert.Empty(await store.GetAllAsync());
    }

    [Fact]
    public async Task Scan_IsDedupedPerSource_SoTicksDoNotPileUp()
    {
        var (ctx, chId) = await SeedTorrentChapter();
        var torrent = NewTorrentClient();
        torrent.Setup(t => t.GetStatus(chId.Key, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DownloadStatus.Completed(Path.Combine(_root, "out")));
        var store = new InMemoryJobStore();

        await new TorrentCompletionReconciler(ctx, torrent.Object, Connectors, store, new FakeClock(DateTime.UtcNow)).ReconcileAsync(default);
        await new TorrentCompletionReconciler(ctx, torrent.Object, Connectors, store, new FakeClock(DateTime.UtcNow)).ReconcileAsync(default);

        Assert.Single(await store.GetAllAsync());
    }
}
