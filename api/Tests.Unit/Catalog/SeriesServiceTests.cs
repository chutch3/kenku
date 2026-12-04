using API.Schema.ActionsContext;
using API.Schema.ActionsContext.Actions;
using API.Schema.JobsContext;
using API.Schema.SeriesContext;
using API;
using API.Schema.SeriesContext.MetadataFetchers;
using API.Jobs;
using API.Platform;
using API.Sources;
using API.Catalog;
using API.Chapters;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace API.Tests.Unit.Catalog;

public class SeriesServiceTests : IDisposable
{
    private sealed class RecordingFetcher(string name) : MetadataFetcher(name)
    {
        public List<MetadataEntry> Updated { get; } = [];
        public override Task<MetadataSearchResult[]> SearchMetadataEntry(Series manga) => throw new NotSupportedException();
        public override Task<MetadataSearchResult[]> SearchMetadataEntry(string searchTerm) => throw new NotSupportedException();

        public override Task UpdateMetadata(MetadataEntry metadataEntry, SeriesContext dbContext, CancellationToken token)
        {
            Updated.Add(metadataEntry);
            return Task.CompletedTask;
        }
    }

    private sealed class FailingSaveContext(DbContextOptions<SeriesContext> options) : SeriesContext(options)
    {
        internal override Task<(bool success, string? exceptionMessage)> Sync(CancellationToken token, Type? trigger = null, string? reason = null) =>
            Task.FromResult<(bool, string?)>((false, "disk full"));
    }

    private readonly SeriesContext _series = new(new DbContextOptionsBuilder<SeriesContext>()
        .UseInMemoryDatabase("rollup-" + Guid.NewGuid().ToString("N")).Options);
    private readonly JobsContext _jobs = new(new DbContextOptionsBuilder<JobsContext>()
        .UseInMemoryDatabase("rollup-jobs-" + Guid.NewGuid().ToString("N")).Options);
    private readonly ActionsContext _actions = new(new DbContextOptionsBuilder<ActionsContext>()
        .UseInMemoryDatabase("rollup-actions-" + Guid.NewGuid().ToString("N")).Options);

    private static SeriesService Service(IEnumerable<MetadataFetcher>? fetchers = null)
    {
        var store = new InMemoryJobStore();
        var clock = new FakeClock();
        return new SeriesService(new SourceRegistry([]), store, clock, new SeriesJobs(store, clock, new KenkuSettings()),
            new RunningJobRegistry(), fetchers ?? []);
    }

    public void Dispose()
    {
        _series.Dispose();
        _jobs.Dispose();
        _actions.Dispose();
    }

    private async Task<Series> SeedSeries(string name)
    {
        var manga = new Series(name, "", "", SeriesReleaseStatus.Continuing, [], [], [], []);
        _series.Series.Add(manga);
        await _series.SaveChangesAsync();
        return manga;
    }

    private async Task<Series> SeedSeriesWithEntries(string name, params (MetadataFetcher fetcher, string identifier)[] entries)
    {
        var series = new Series(name, "", "", SeriesReleaseStatus.Continuing, [], [], [], []);
        _series.Series.Add(series);
        foreach ((MetadataFetcher fetcher, string identifier) in entries)
            _series.MetadataEntries.Add(new MetadataEntry(fetcher, series, identifier));
        await _series.SaveChangesAsync();
        return series;
    }

    [Fact]
    public async Task ASeriesWithNoChaptersOrJobs_StillGetsAZeroRollupRow()
    {
        var manga = await SeedSeries("Empty");

        var rollups = await Service().GetRollupAsync(_series, _jobs, _actions, CancellationToken.None);

        var rollup = Assert.Single(rollups, r => r.SeriesId == manga.Key);
        Assert.Equal(0, rollup.WantedChapters);
        Assert.Equal(0, rollup.DownloadedChapters);
        Assert.Null(rollup.LastError);
        Assert.Null(rollup.LastSyncAt);
    }

    [Fact]
    public async Task LastError_IsTheMostRecentFailure_NotTheFirst()
    {
        var manga = await SeedSeries("Saga");
        var older = new Job(SyncSeriesChaptersHandler.Type, "{}", new DateTime(2026, 1, 1), resourceKey: manga.Key)
            { Status = JobStatus.NeedsAttention, Error = "older error", FinishedAt = new DateTime(2026, 1, 1) };
        var newer = new Job(SyncSeriesChaptersHandler.Type, "{}", new DateTime(2026, 2, 1), resourceKey: manga.Key)
            { Status = JobStatus.NeedsAttention, Error = "newer error", FinishedAt = new DateTime(2026, 2, 1) };
        _jobs.JobQueue.AddRange(older, newer);
        await _jobs.SaveChangesAsync();

        var rollups = await Service().GetRollupAsync(_series, _jobs, _actions, CancellationToken.None);

        Assert.Equal("newer error", Assert.Single(rollups).LastError);
    }

    [Fact]
    public async Task LastSync_IsTheLatestRetrievedRecord_WithItsCount()
    {
        var manga = await SeedSeries("Saga");
        _actions.Actions.Add(new ChaptersRetrievedActionRecord(manga, 3) { PerformedAt = new DateTime(2026, 1, 1) });
        _actions.Actions.Add(new ChaptersRetrievedActionRecord(manga, 22) { PerformedAt = new DateTime(2026, 2, 1) });
        await _actions.SaveChangesAsync();

        var rollups = await Service().GetRollupAsync(_series, _jobs, _actions, CancellationToken.None);

        var rollup = Assert.Single(rollups);
        Assert.Equal(new DateTime(2026, 2, 1), rollup.LastSyncAt);
        Assert.Equal(22, rollup.LastSyncChapterCount);
    }

    [Fact]
    public async Task RefreshMetadata_RunsEachEntrysFetcher_AndRecordsAMetadataUpdatedActionForEach()
    {
        var metron = new RecordingFetcher("Metron");
        var mal = new RecordingFetcher("MyAnimeList");
        Series series = await SeedSeriesWithEntries("Berserk", (metron, "m-1"), (mal, "a-1"));

        await Service([metron, mal]).RefreshMetadataAsync(_series, _actions, series.Key, CancellationToken.None);

        Assert.Equal(["m-1"], metron.Updated.Select(e => e.Identifier));
        Assert.Equal(["a-1"], mal.Updated.Select(e => e.Identifier));
        var actions = await _actions.Actions.OfType<MetadataUpdatedActionRecord>().ToListAsync();
        Assert.Equal(["Metron", "MyAnimeList"], actions.Select(a => a.MetadataFetcher).Order());
        Assert.All(actions, a => Assert.Equal(series.Key, a.SeriesId));
    }

    [Fact]
    public async Task RefreshMetadata_SkipsAnEntryWhoseFetcherIsNotRegistered()
    {
        var metron = new RecordingFetcher("Metron");
        var unregistered = new RecordingFetcher("Gone");
        Series series = await SeedSeriesWithEntries("Berserk", (metron, "m-1"), (unregistered, "g-1"));

        await Service([metron]).RefreshMetadataAsync(_series, _actions, series.Key, CancellationToken.None);

        Assert.Empty(unregistered.Updated);
        var action = Assert.Single(await _actions.Actions.OfType<MetadataUpdatedActionRecord>().ToListAsync());
        Assert.Equal("Metron", action.MetadataFetcher);
    }

    [Fact]
    public async Task RefreshMetadata_OnlyTouchesTheRequestedSeries()
    {
        var metron = new RecordingFetcher("Metron");
        Series wanted = await SeedSeriesWithEntries("Berserk", (metron, "m-1"));
        await SeedSeriesWithEntries("Vagabond", (metron, "m-2"));

        await Service([metron]).RefreshMetadataAsync(_series, _actions, wanted.Key, CancellationToken.None);

        Assert.Equal(["m-1"], metron.Updated.Select(e => e.Identifier));
        Assert.Single(await _actions.Actions.OfType<MetadataUpdatedActionRecord>().ToListAsync());
    }

    [Fact]
    public async Task RefreshMetadata_ForASeriesWithNoEntries_RecordsNothing()
    {
        Series series = await SeedSeriesWithEntries("Berserk");

        await Service([new RecordingFetcher("Metron")]).RefreshMetadataAsync(_series, _actions, series.Key, CancellationToken.None);

        Assert.Empty(await _actions.Actions.ToListAsync());
    }

    [Fact]
    public async Task RemoveNoDownloadSeries_RemovesUntrackedSeriesNoSourceDownloadsFrom()
    {
        var junk = await SeedSeries("Junk");
        junk.SourceIds.Add(new SourceId<Series>(junk, "MangaDex", "id", null, false));
        await _series.SaveChangesAsync();

        string? error = await Service().RemoveNoDownloadSeriesAsync(_series, CancellationToken.None);

        Assert.Null(error);
        Assert.Empty(await _series.Series.ToListAsync());
    }

    [Fact]
    public async Task RemoveNoDownloadSeries_SparesTrackedSeries_WatchlistAndPausedAreNotJunk()
    {
        var watchlisted = new Series("Watchlisted", "Desc", "c", SeriesReleaseStatus.Continuing, [], [], [], []) { IsTracked = true };
        _series.Series.Add(watchlisted);
        await SeedSeries("Untracked");

        await Service().RemoveNoDownloadSeriesAsync(_series, CancellationToken.None);

        Assert.Equal("Watchlisted", Assert.Single(await _series.Series.ToListAsync()).Name);
    }

    [Fact]
    public async Task RemoveNoDownloadSeries_SparesAnUntrackedSeriesThatADownloadSourceStillServes()
    {
        var served = await SeedSeries("Served");
        served.SourceIds.Add(new SourceId<Series>(served, "MangaDex", "id", null, true));
        await _series.SaveChangesAsync();

        await Service().RemoveNoDownloadSeriesAsync(_series, CancellationToken.None);

        Assert.Equal("Served", Assert.Single(await _series.Series.ToListAsync()).Name);
    }

    [Fact]
    public async Task RemoveNoDownloadSeries_WhenTheSaveFails_ReturnsTheErrorMessage()
    {
        await using var failing = new FailingSaveContext(new DbContextOptionsBuilder<SeriesContext>()
            .UseInMemoryDatabase("failing-" + Guid.NewGuid().ToString("N")).Options);

        string? error = await Service().RemoveNoDownloadSeriesAsync(failing, CancellationToken.None);

        Assert.Equal("disk full", error);
    }
}
