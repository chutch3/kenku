using API.Tests;
using API.Schema.JobsContext;
using API.Schema.SeriesContext;
using API;
using API.Jobs;
using API.Sources;
using API.Chapters.Acquisition;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace API.Tests.Unit.Chapters.Acquisition;

/// <summary>
/// The download reconciler that replaced StartNewChapterDownloads: it enqueues a DownloadChapter job per
/// wanted-but-missing chapter, deduped per source-id and keyed on the series — so a chapter is never
/// double-queued and one series can't hog the pool (the #31 loop is closed, not just slowed).
/// </summary>
public class DownloadReconcilerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "kenku-dlr-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { /* best effort */ }
    }

    private SeriesContext NewContext()
    {
        var options = new DbContextOptionsBuilder<SeriesContext>()
            .UseInMemoryDatabase("dlr-" + Guid.NewGuid().ToString("N")).Options;
        return new SeriesContext(options);
    }

    private async Task<(SeriesContext ctx, Series manga)> SeedSeries()
    {
        var ctx = NewContext();
        var library = new FileLibrary(_root, "Lib");
        ctx.FileLibraries.Add(library);
        var manga = new Series("Test Series", "", "u", SeriesReleaseStatus.Continuing, [], [], [], [], library);
        ctx.Series.Add(manga);
        await ctx.SaveChangesAsync();
        return (ctx, manga);
    }

    private static void AddChapter(SeriesContext ctx, Series manga, string number, bool downloaded = false,
        bool useForDownload = true, bool bundled = false, string sourceName = "MockConnector")
    {
        var chapter = new Chapter(manga, number, null, null) { Downloaded = downloaded, IsBundled = bundled };
        ctx.Chapters.Add(chapter);
        ctx.ChapterSourceIds.Add(new SourceId<Chapter>(chapter, sourceName, $"site{number}", $"url{number}", useForDownload));
    }

    [Fact]
    public async Task Scan_EnqueuesADownloadJobPerMissingChapter_KeyedOnTheSeries()
    {
        var (ctx, manga) = await SeedSeries();
        AddChapter(ctx, manga, "1");
        AddChapter(ctx, manga, "2");
        AddChapter(ctx, manga, "3", downloaded: true);          // already downloaded → skip
        AddChapter(ctx, manga, "4", useForDownload: false);     // not wanted → skip
        AddChapter(ctx, manga, "5", bundled: true);             // bundled → skip
        await ctx.SaveChangesAsync();
        var store = new InMemoryJobStore();

        int enqueued = await new DownloadReconciler(ctx, store, new FakeClock(DateTime.UtcNow), [], new KenkuSettings { DownloadMaxAttempts = 5 }).ReconcileAsync(default);

        Assert.Equal(2, enqueued);
        var jobs = await store.GetAllAsync();
        Assert.Equal(2, jobs.Count);
        Assert.All(jobs, j => Assert.Equal(DownloadChapterHandler.Type, j.Type));
        Assert.All(jobs, j => Assert.Equal(manga.Key, j.ResourceKey));
    }

    [Fact]
    public async Task Scan_StampsTheConfiguredAttemptBudget_OnEachDownloadJob()
    {
        var (ctx, manga) = await SeedSeries();
        AddChapter(ctx, manga, "1");
        await ctx.SaveChangesAsync();
        var store = new InMemoryJobStore();

        await new DownloadReconciler(ctx, store, new FakeClock(DateTime.UtcNow), [], new KenkuSettings { DownloadMaxAttempts = 9 }).ReconcileAsync(default);

        var job = Assert.Single(await store.GetAllAsync());
        Assert.Equal(9, job.MaxAttempts); // the user-configured retry budget, not the hardcoded 5
    }

    [Fact]
    public async Task Scan_IsDeduped_SoAChapterIsNeverQueuedTwice()
    {
        var (ctx, manga) = await SeedSeries();
        AddChapter(ctx, manga, "1");
        await ctx.SaveChangesAsync();
        var store = new InMemoryJobStore();

        await new DownloadReconciler(ctx, store, new FakeClock(DateTime.UtcNow), [], new KenkuSettings { DownloadMaxAttempts = 5 }).ReconcileAsync(default);
        await new DownloadReconciler(ctx, store, new FakeClock(DateTime.UtcNow), [], new KenkuSettings { DownloadMaxAttempts = 5 }).ReconcileAsync(default);

        Assert.Single(await store.GetAllAsync()); // second tick coalesced on dedup key — no re-queue loop
    }

    [Fact]
    public async Task Scan_RetiresAParkedFailure_WhenItsChapterIsAlreadyDownloaded()
    {
        var (ctx, manga) = await SeedSeries();
        AddChapter(ctx, manga, "1", downloaded: true); // the goal is already met
        await ctx.SaveChangesAsync();
        var sourceId = await ctx.ChapterSourceIds.SingleAsync();
        var store = new InMemoryJobStore();

        // A download job that failed earlier and parked in NeedsAttention — but the chapter has since
        // landed on disk by another path (disk scan, manual placement, a later attempt).
        var parked = await store.EnqueueAsync(new Job(DownloadChapterHandler.Type,
            DownloadChapterHandler.PayloadFor(sourceId.Key), DateTime.UtcNow,
            resourceKey: manga.Key, dedupKey: DownloadReconciler.DedupKey(sourceId.Key)));
        parked.Status = JobStatus.NeedsAttention;
        await store.UpdateAsync(parked);

        var now = DateTime.UtcNow;
        await new DownloadReconciler(ctx, store, new FakeClock(now), [], new KenkuSettings { DownloadMaxAttempts = 5 }).ReconcileAsync(default);

        var job = Assert.Single(await store.GetAllAsync());
        // The zombie is retired: it no longer pins the series to "needs attention" nor blocks re-enqueue.
        Assert.Equal(JobStatus.Cancelled, job.Status);
        Assert.Equal(now, job.FinishedAt);
    }

    [Fact]
    public async Task Scan_KeepsAParkedFailure_WhenItsChapterIsStillMissing()
    {
        var (ctx, manga) = await SeedSeries();
        AddChapter(ctx, manga, "1"); // still missing — the failure is real, not a zombie
        await ctx.SaveChangesAsync();
        var sourceId = await ctx.ChapterSourceIds.SingleAsync();
        var store = new InMemoryJobStore();

        var parked = await store.EnqueueAsync(new Job(DownloadChapterHandler.Type,
            DownloadChapterHandler.PayloadFor(sourceId.Key), DateTime.UtcNow,
            resourceKey: manga.Key, dedupKey: DownloadReconciler.DedupKey(sourceId.Key)));
        parked.Status = JobStatus.NeedsAttention;
        await store.UpdateAsync(parked);

        await new DownloadReconciler(ctx, store, new FakeClock(DateTime.UtcNow), [], new KenkuSettings { DownloadMaxAttempts = 5 }).ReconcileAsync(default);

        // A real failure awaiting the user is left alone (and #31: not blindly retried). Asserted on the
        // job itself, not the queue size, so it doesn't depend on the store's coalescing behaviour.
        var kept = await store.GetAsync(parked.Key);
        Assert.Equal(JobStatus.NeedsAttention, kept!.Status);
    }

    [Fact]
    public async Task Scan_LeavesTorrentChaptersToTheTorrentReconciler()
    {
        var (ctx, manga) = await SeedSeries();
        AddChapter(ctx, manga, "1", sourceName: "Torrents");
        AddChapter(ctx, manga, "2", sourceName: "Scraper");
        await ctx.SaveChangesAsync();
        var store = new InMemoryJobStore();
        var settings = new KenkuSettings { AppData = "/tmp", DownloadMaxAttempts = 5 };
        IEnumerable<SeriesSource> sources =
            [new FakeSeriesSource("Torrents", settings, AcquisitionKind.Torrent), new FakeSeriesSource("Scraper", settings)];

        int enqueued = await new DownloadReconciler(ctx, store, new FakeClock(DateTime.UtcNow), sources, settings).ReconcileAsync(default);

        Assert.Equal(1, enqueued);
        Assert.Equal(DownloadReconciler.DedupKey((await ctx.ChapterSourceIds.SingleAsync(i => i.SeriesSourceName == "Scraper")).Key),
            Assert.Single(await store.GetAllAsync()).DedupKey);
    }

    [Fact]
    public async Task Scan_KeepsAParkedFailureOfATorrentChapter_WhileItIsStillMissing()
    {
        var (ctx, manga) = await SeedSeries();
        AddChapter(ctx, manga, "1", sourceName: "Torrents");
        await ctx.SaveChangesAsync();
        var sourceId = await ctx.ChapterSourceIds.SingleAsync();
        var store = new InMemoryJobStore();
        var settings = new KenkuSettings { AppData = "/tmp", DownloadMaxAttempts = 5 };
        var parked = await store.EnqueueAsync(new Job(DownloadChapterHandler.Type,
            DownloadChapterHandler.PayloadFor(sourceId.Key), DateTime.UtcNow,
            resourceKey: manga.Key, dedupKey: DownloadReconciler.DedupKey(sourceId.Key)));
        parked.Status = JobStatus.NeedsAttention;
        await store.UpdateAsync(parked);

        await new DownloadReconciler(ctx, store, new FakeClock(DateTime.UtcNow),
            [new FakeSeriesSource("Torrents", settings, AcquisitionKind.Torrent)], settings).ReconcileAsync(default);

        Assert.Equal(JobStatus.NeedsAttention, (await store.GetAsync(parked.Key))!.Status);
    }
}
