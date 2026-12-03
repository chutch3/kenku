using System.Text.Json;
using API.Schema.SeriesContext;
using API;
using API.Jobs;
using API.Catalog.Covers;
using API.Catalog;
using API.Chapters;
using Xunit;

namespace API.Tests.Unit.Catalog;

/// <summary>The jobs queued whenever a series source should be (re)pulled, keyed and deduped like the reconcilers'.</summary>
public class SeriesJobsTests
{
    private readonly InMemoryJobStore _store = new();
    private SeriesJobs Jobs => new(_store, new FakeClock(), new KenkuSettings { DownloadLanguage = "fr" });

    private static SourceId<Series> Source()
    {
        var series = new Series("Berserk", "", "u", SeriesReleaseStatus.Continuing, [], [], [], []);
        return new SourceId<Series>(series, "MangaDex", "site-id", "url", true);
    }

    [Fact]
    public async Task CoverAndSync_QueuesBoth_OnTheSeries_DedupedWithTheReconcilers()
    {
        SourceId<Series> source = Source();

        await Jobs.EnqueueCoverAndSyncAsync(source, default);
        await Jobs.EnqueueCoverAndSyncAsync(source, default);

        var jobs = await _store.GetAllAsync();
        var cover = Assert.Single(jobs, j => j.Type == DownloadCoverHandler.Type);
        var sync = Assert.Single(jobs, j => j.Type == SyncSeriesChaptersHandler.Type);
        Assert.Equal(MissingCoverReconciler.DedupKey(source.ObjId), cover.DedupKey);
        Assert.Equal(SeriesChapterSyncReconciler.DedupKey(source.Key), sync.DedupKey);
        Assert.All(jobs, j => Assert.Equal(source.ObjId, j.ResourceKey));
    }

    [Fact]
    public async Task Sync_UsesTheConfiguredDownloadLanguage()
    {
        await Jobs.EnqueueSyncAsync(Source(), default);

        var payload = JsonSerializer.Deserialize<SyncSeriesChaptersPayload>(Assert.Single(await _store.GetAllAsync()).Payload)!;
        Assert.Equal("fr", payload.Language);
    }

    [Fact]
    public async Task CoverRefresh_IsAForcedRefresh_ThatAQueuedMissingCoverFetchCannotAbsorb()
    {
        SourceId<Series> source = Source();
        await Jobs.EnqueueCoverAsync(source, default);

        var refresh = await Jobs.EnqueueCoverRefreshAsync(source, default);

        Assert.Equal(2, (await _store.GetAllAsync()).Count);
        Assert.True(JsonSerializer.Deserialize<DownloadCoverPayload>(refresh.Payload)!.Refresh);
    }
}
