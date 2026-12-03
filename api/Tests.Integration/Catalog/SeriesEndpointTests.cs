using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using API.Schema.ActionsContext;
using API.Schema.ActionsContext.Actions;
using API.Schema.JobsContext;
using API.Schema.SeriesContext;
using API;
using API.Jobs;
using API.Tests.Integration;
using API.Torrents;
using API.Catalog.Covers;
using API.Chapters;
using API.Chapters.Acquisition;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using JobEntity = API.Schema.JobsContext.Job;
using QueuedJob = API.Jobs.Dtos.QueuedJob;
using SeriesRollup = API.Catalog.Dtos.SeriesRollup;

namespace API.Tests.Integration.Catalog;

/// <summary>The /v2/Series endpoints against the hosted app: real Postgres, connector HTTP stubbed with Fire Punch.</summary>
[Trait("Category", "Integration")]
public class SeriesEndpointTests() : OutboundHttpIntegrationTest(ConnectorReturning(IntegrationFixtures.WeebCentralFirePunchHtml))
{
    private sealed class RecordingDownloadClient : IDownloadClient
    {
        public readonly List<string> Removed = [];
        public Task<string?> Add(string downloadUrl, string saveDir, string tag, CancellationToken ct) => Task.FromResult<string?>(tag);
        public Task<DownloadStatus?> GetStatus(string tag, CancellationToken ct) => Task.FromResult<DownloadStatus?>(null);
        public Task Remove(string tag, bool deleteData, CancellationToken ct)
        {
            Removed.Add(tag);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<DownloadEntry>> List(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<DownloadEntry>>([]);
    }

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly RecordingDownloadClient _downloadClient = new();

    protected override void ConfigureServices(IServiceCollection services) =>
        services.AddSingleton<IDownloadClient>(_downloadClient);

    private async Task AddFirePunch(bool download)
    {
        string libraryKey = await SeedLibrary();
        var response = await App.CreateClient().PostAsync(
            $"/v2/Series/unknown/ChangeLibrary/{libraryKey}?connectorName=WeebCentral&connectorSeriesId=wc-1&download={download}", null);
        response.EnsureSuccessStatusCode();
    }

    private Task<SourceId<Series>> FirePunchSource() => App.WithSeriesContext(c =>
        c.SeriesSourceIds.Include(id => id.Obj).SingleAsync(id => id.Obj.Name == "Fire Punch"));

    private Task<List<JobEntity>> Jobs() => App.WithJobsContext(c => c.JobQueue.ToListAsync());

    private Task ClearJobs() => App.WithJobsContext(async c => { c.JobQueue.RemoveRange(c.JobQueue); return await c.SaveChangesAsync(); });

    // ChangeLibrary: the one-decision add flow behind the search-page modal.

    [Fact]
    public async Task AddAndDownload_EnablesTheSource_AndQueuesCoverAndSync()
    {
        await AddFirePunch(download: true);

        Assert.True((await FirePunchSource()).UseForDownload, "Add & download must enable the source it was added from");
        List<JobEntity> jobs = await Jobs();
        Assert.Contains(jobs, j => j.Type == SyncSeriesChaptersHandler.Type);
        Assert.Contains(jobs, j => j.Type == DownloadCoverHandler.Type);
    }

    [Fact]
    public async Task AddOnly_TracksWithoutEnablingTheSource_ButStillSyncsTheChapterList()
    {
        await AddFirePunch(download: false);

        Assert.False((await FirePunchSource()).UseForDownload, "Add only must not start downloads");
        Assert.Contains(await Jobs(), j => j.Type == SyncSeriesChaptersHandler.Type);
    }

    [Fact]
    public async Task AddAndDownload_DoesNotCrash_WhenMergingIntoAnExistingSeriesWithChapters()
    {
        // Re-adding a series that already exists (unknown key → GetSeriesFromId → UpsertSeries merge)
        // loads the existing chapters via SeriesIncludeAll, which doesn't ThenInclude chapter SourceIds
        // — so under SplitQuery they're null. The download=true source-enable loop dereferenced that,
        // a bare 500 (the real WeebCentral re-add crash).
        string libraryKey = await App.WithSeriesContext(async ctx =>
        {
            var library = new FileLibrary(Path.Combine(Path.GetTempPath(), "kenku-nullsrc-" + Guid.NewGuid().ToString("N")), "Lib");
            ctx.FileLibraries.Add(library);
            var manga = new Series("Fire Punch", "", "http://x/c.jpg", SeriesReleaseStatus.Continuing, [], [], [], [], library)
                { IsTracked = true };
            manga.SourceIds.Add(new SourceId<Series>(manga, "WeebCentral", "wc-1", "https://weebcentral.com/series/wc-1"));
            ctx.Series.Add(manga);
            ctx.Chapters.Add(new Chapter(manga, "1", null, null));
            await ctx.SaveChangesAsync();
            return library.Key;
        });

        var response = await App.CreateClient().PostAsync(
            $"/v2/Series/unknown/ChangeLibrary/{libraryKey}?connectorName=WeebCentral&connectorSeriesId=wc-1&download=true", null);

        response.EnsureSuccessStatusCode();
    }

    // Sync, DownloadFrom

    [Fact]
    public async Task SyncNow_QueuesChapterSyncAndCover_ForTheSeriesSources()
    {
        await AddFirePunch(download: true);
        string seriesId = (await FirePunchSource()).ObjId;
        await ClearJobs();

        var response = await App.CreateClient().PostAsync($"/v2/Series/{seriesId}/Sync", null);
        response.EnsureSuccessStatusCode();

        List<JobEntity> jobs = await Jobs();
        Assert.Contains(jobs, j => j.Type == SyncSeriesChaptersHandler.Type);
        Assert.Contains(jobs, j => j.Type == DownloadCoverHandler.Type);
    }

    [Fact]
    public async Task MarkAsRequested_EnqueuesDownloadCoverAndSyncChaptersJobs()
    {
        await AddFirePunch(download: false);
        string seriesId = (await FirePunchSource()).ObjId;
        await ClearJobs();

        var response = await App.CreateClient().PatchAsync($"/v2/Series/{seriesId}/DownloadFrom/WeebCentral/true", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        List<JobEntity> jobs = await Jobs();
        Assert.Contains(jobs, j => j.Type == DownloadCoverHandler.Type);
        Assert.Contains(jobs, j => j.Type == SyncSeriesChaptersHandler.Type);
    }

    // Cover

    private async Task<(string seriesId, string coverPath)> SeedCachedCover(byte[] bytes)
    {
        var settings = App.Services.GetRequiredService<KenkuSettings>();
        string seriesId = await App.WithSeriesContext(async ctx =>
        {
            var manga = new Series("Crossed", "", "https://cdn.example/c.jpg", SeriesReleaseStatus.Completed, [], [], [], [])
                { CoverFileNameInCache = $"cover-{Guid.NewGuid():N}.jpg" };
            ctx.Series.Add(manga);
            await ctx.SaveChangesAsync();
            return manga.Key;
        });
        string fileName = await App.WithSeriesContext(c => c.Series.Where(s => s.Key == seriesId).Select(s => s.CoverFileNameInCache!).SingleAsync());
        Directory.CreateDirectory(settings.CoverImageCacheMedium);
        string path = Path.Join(settings.CoverImageCacheMedium, fileName);
        await File.WriteAllBytesAsync(path, bytes);
        return (seriesId, path);
    }

    [Fact]
    public async Task Series_CarryTheirCachedCoverFileName_SoTheCoverUrlChangesWithTheImage()
    {
        string libraryKey = await SeedLibrary();
        string seriesId = await App.WithSeriesContext(async ctx =>
        {
            var library = await ctx.FileLibraries.FindAsync(libraryKey);
            var manga = new Series("Crossed", "", "https://cdn.example/c.jpg", SeriesReleaseStatus.Completed, [], [], [], [], library)
                { CoverFileNameInCache = "cdn.example-crossed.Src.0123456789ab.jpg", IsTracked = true };
            ctx.Series.Add(manga);
            await ctx.SaveChangesAsync();
            return manga.Key;
        });
        using var client = App.CreateClient();

        var one = await client.GetFromJsonAsync<JsonElement>($"/v2/Series/{seriesId}");
        var all = await client.GetFromJsonAsync<JsonElement>("/v2/Series");

        Assert.Equal("cdn.example-crossed.Src.0123456789ab.jpg", one.GetProperty("coverFileName").GetString());
        Assert.Equal("cdn.example-crossed.Src.0123456789ab.jpg",
            all.EnumerateArray().Single(s => s.GetProperty("key").GetString() == seriesId).GetProperty("coverFileName").GetString());
    }

    [Fact]
    public async Task Cover_MustBeRevalidated_AndCarriesAnETag()
    {
        (string seriesId, _) = await SeedCachedCover([1, 2, 3]);

        var response = await App.CreateClient().GetAsync($"/v2/Series/{seriesId}/Cover/Medium");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoCache);
        Assert.NotNull(response.Headers.ETag);
    }

    [Fact]
    public async Task Cover_IsNotModified_WhenTheBrowserHasTheCurrentCopy()
    {
        (string seriesId, _) = await SeedCachedCover([1, 2, 3]);
        using var client = App.CreateClient();
        var first = await client.GetAsync($"/v2/Series/{seriesId}/Cover/Medium");

        using var revalidate = new HttpRequestMessage(HttpMethod.Get, $"/v2/Series/{seriesId}/Cover/Medium");
        revalidate.Headers.IfNoneMatch.Add(first.Headers.ETag!);
        var second = await client.SendAsync(revalidate);

        Assert.Equal(HttpStatusCode.NotModified, second.StatusCode);
    }

    [Fact]
    public async Task Cover_IsSentAgain_OnceTheCachedFileChanges()
    {
        (string seriesId, string path) = await SeedCachedCover([1, 2, 3]);
        using var client = App.CreateClient();
        var first = await client.GetAsync($"/v2/Series/{seriesId}/Cover/Medium");
        await File.WriteAllBytesAsync(path, [4, 5, 6, 7]);
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(1));

        using var revalidate = new HttpRequestMessage(HttpMethod.Get, $"/v2/Series/{seriesId}/Cover/Medium");
        revalidate.Headers.IfNoneMatch.Add(first.Headers.ETag!);
        var second = await client.SendAsync(revalidate);

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal([4, 5, 6, 7], await second.Content.ReadAsByteArrayAsync());
    }

    // Cover/Refresh

    [Fact]
    public async Task RefreshCover_QueuesAForcedCoverRefresh_AndPointsAtTheJob()
    {
        await AddFirePunch(download: true);
        string seriesId = (await FirePunchSource()).ObjId;
        await ClearJobs();

        var response = await App.CreateClient().PostAsync($"/v2/Series/{seriesId}/Cover/Refresh", null);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        QueuedJob? job = await response.Content.ReadFromJsonAsync<QueuedJob>(Json);
        Assert.NotNull(job);
        Assert.Equal(DownloadCoverHandler.Type, job.Type);
        Assert.Equal($"/v2/JobQueue/{job.Key}", response.Headers.Location?.ToString());
        Assert.True(JsonSerializer.Deserialize<DownloadCoverPayload>(job.Payload)?.Refresh);
    }

    [Fact]
    public async Task RefreshCover_Twice_ReturnsTheSameQueuedJob()
    {
        await AddFirePunch(download: true);
        string seriesId = (await FirePunchSource()).ObjId;

        var first = await (await App.CreateClient().PostAsync($"/v2/Series/{seriesId}/Cover/Refresh", null)).Content.ReadFromJsonAsync<QueuedJob>(Json);
        var second = await (await App.CreateClient().PostAsync($"/v2/Series/{seriesId}/Cover/Refresh", null)).Content.ReadFromJsonAsync<QueuedJob>(Json);

        Assert.Equal(first?.Key, second?.Key);
    }

    [Fact]
    public async Task RefreshCover_ForAnUnknownSeries_Is404()
    {
        var response = await App.CreateClient().PostAsync("/v2/Series/nope/Cover/Refresh", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // Source/{key}/Rematch: when a stored connector id is wrong (the "I am a hero" case), the link is
    // REPLACED (its key derives from the site id), download preference carries over, and a sync is queued.

    [Fact]
    public async Task Rematch_ReplacesTheSourceLink_KeepsDownloadPreference_AndQueuesASync()
    {
        string libraryKey = await SeedLibrary();
        (string seriesId, string oldSourceKey) = await App.WithSeriesContext(async ctx =>
        {
            var library = await ctx.FileLibraries.FindAsync(libraryKey);
            var manga = new Series("I Am A Hero", "d", "u", SeriesReleaseStatus.Continuing, [], [], [], [], library);
            var source = new SourceId<Series>(manga, "WeebCentral", "01ABC/I-Am-A-Hero", null, true);
            manga.SourceIds.Add(source);
            ctx.Series.Add(manga);
            await ctx.SaveChangesAsync();
            return (manga.Key, source.Key);
        });

        var response = await App.CreateClient().PostAsJsonAsync(
            $"/v2/Series/{seriesId}/Source/{oldSourceKey}/Rematch",
            new { idOnConnectorSite = "01ABC", websiteUrl = "https://weebcentral.com/series/01ABC" });
        response.EnsureSuccessStatusCode();

        var sources = await App.WithSeriesContext(c =>
            c.SeriesSourceIds.Where(id => id.ObjId == seriesId).ToListAsync());
        SourceId<Series> replacement = Assert.Single(sources);
        Assert.Equal("01ABC", replacement.IdOnConnectorSite);
        Assert.Equal("WeebCentral", replacement.SeriesSourceName);
        Assert.True(replacement.UseForDownload, "download preference must survive the re-match");
        Assert.NotEqual(oldSourceKey, replacement.Key);

        var sync = Assert.Single(await Jobs(), j => j.Type == SyncSeriesChaptersHandler.Type);
        Assert.Equal(replacement.Key, JsonSerializer.Deserialize<SyncSeriesChaptersPayload>(sync.Payload)!.SourceIdKey);
    }

    [Fact]
    public async Task Rematch_OnAForeignSeries_IsNotFound()
    {
        string libraryKey = await SeedLibrary();
        string sourceKey = await App.WithSeriesContext(async ctx =>
        {
            var library = await ctx.FileLibraries.FindAsync(libraryKey);
            var manga = new Series("Other", "d", "u", SeriesReleaseStatus.Continuing, [], [], [], [], library);
            var source = new SourceId<Series>(manga, "WeebCentral", "x", null);
            manga.SourceIds.Add(source);
            ctx.Series.Add(manga);
            await ctx.SaveChangesAsync();
            return source.Key;
        });

        var response = await App.CreateClient().PostAsJsonAsync(
            $"/v2/Series/not-that-series/Source/{sourceKey}/Rematch", new { idOnConnectorSite = "y" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // Rollup: actual download progress, job counts and the last failure, so the library badge tells the
    // truth ('Downloading' used to mean only 'a source is enabled').

    [Fact]
    public async Task Rollup_ReportsProgress_JobCounts_AndTheLastFailure_PerSeries()
    {
        string seriesKey = await App.WithSeriesContext(async ctx =>
        {
            var library = new FileLibrary("/tmp/rollup-lib", "Lib");
            ctx.FileLibraries.Add(library);
            var manga = new Series("Saga", "", "", SeriesReleaseStatus.Continuing, [], [], [], [], library);
            ctx.Series.Add(manga);
            for (int i = 1; i <= 3; i++)
            {
                var chapter = new Chapter(manga, i.ToString(), null, null) { Downloaded = i == 1 };
                ctx.Chapters.Add(chapter);
                ctx.ChapterSourceIds.Add(new SourceId<Chapter>(chapter, "Src", $"c{i}", null, true));
            }
            await ctx.SaveChangesAsync();
            return manga.Key;
        });

        using (var scope = App.Services.CreateScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IJobStore>();
            await store.EnqueueAsync(new JobEntity(DownloadChapterHandler.Type, "{}", DateTime.UtcNow, resourceKey: seriesKey));
            await store.EnqueueAsync(new JobEntity(DownloadChapterHandler.Type, "{}", DateTime.UtcNow, resourceKey: seriesKey));
            var broken = await store.EnqueueAsync(new JobEntity(SyncSeriesChaptersHandler.Type, "{}", DateTime.UtcNow, resourceKey: seriesKey));
            broken.Status = JobStatus.NeedsAttention;
            broken.Error = "chapter list request failed: HTTP 404";
            await store.UpdateAsync(broken);
        }

        using (var scope = App.Services.CreateScope())
        {
            var actions = scope.ServiceProvider.GetRequiredService<ActionsContext>();
            var series = await App.WithSeriesContext(c => Task.FromResult(c.Series.Single(s => s.Key == seriesKey)));
            actions.Actions.Add(new ChaptersRetrievedActionRecord(series, 3));
            await actions.SaveChangesAsync();
        }

        var rollups = JsonSerializer.Deserialize<List<SeriesRollup>>(
            await App.CreateClient().GetStringAsync("/v2/Series/Rollup"), Json)!;

        SeriesRollup rollup = Assert.Single(rollups, r => r.SeriesId == seriesKey);
        Assert.Equal(3, rollup.WantedChapters);
        Assert.Equal(1, rollup.DownloadedChapters);
        Assert.Equal(2, rollup.QueuedJobs);
        Assert.Equal(0, rollup.RunningJobs);
        Assert.Equal(1, rollup.NeedsAttentionJobs);
        Assert.Contains("404", rollup.LastError);
        Assert.NotNull(rollup.LastSyncAt);
        Assert.Equal(3, rollup.LastSyncChapterCount);
    }

    // DELETE: deleting a series sweeps its operational residue too — outstanding jobs (which would
    // otherwise retry into ghost NeedsAttention rows against vanished SourceIds) and its tagged torrents.

    [Fact]
    public async Task DeletingASeries_RemovesItsJobs_AndReleasesItsTorrents()
    {
        (string seriesId, string chapterSourceKey) = await App.WithSeriesContext(async ctx =>
        {
            var manga = new Series("Invincible", "", "", SeriesReleaseStatus.Continuing, [], [], [], []);
            ctx.Series.Add(manga);
            var chapter = new Chapter(manga, "106", null, null);
            ctx.Chapters.Add(chapter);
            var sourceId = new SourceId<Chapter>(chapter, "Indexers", "106", null, true);
            ctx.ChapterSourceIds.Add(sourceId);
            await ctx.SaveChangesAsync();
            return (manga.Key, sourceId.Key);
        });

        using (var scope = App.Services.CreateScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IJobStore>();
            await store.EnqueueAsync(new JobEntity(DownloadChapterHandler.Type, "{}", DateTime.UtcNow, resourceKey: seriesId));
            var broken = await store.EnqueueAsync(new JobEntity(SyncSeriesChaptersHandler.Type, "{}", DateTime.UtcNow, resourceKey: seriesId));
            broken.Status = JobStatus.NeedsAttention;
            broken.Error = "SourceId not found";
            await store.UpdateAsync(broken);
        }

        var response = await App.CreateClient().DeleteAsync($"/v2/Series/{seriesId}");
        response.EnsureSuccessStatusCode();

        Assert.Empty(await App.WithJobsContext(c => c.JobQueue.Where(j => j.ResourceKey == seriesId).ToListAsync()));
        Assert.Contains(chapterSourceKey, _downloadClient.Removed);
    }

    // Only torrent-kind sources tag the download client; asking it about every scrape/archive chapter
    // turned deletion into one HTTP round-trip per chapter (the slow-delete incident).
    [Fact]
    public async Task DeletingASeries_OnlyReleasesTorrentTaggedChapters()
    {
        (string seriesId, string torrentKey, string scrapeKey) = await App.WithSeriesContext(async ctx =>
        {
            var manga = new Series("The Boys", "", "", SeriesReleaseStatus.Completed, [], [], [], []);
            ctx.Series.Add(manga);
            var torrentChapter = new Chapter(manga, "1", null, null);
            var scrapeChapter = new Chapter(manga, "2", null, null);
            ctx.Chapters.AddRange(torrentChapter, scrapeChapter);
            var torrentId = new SourceId<Chapter>(torrentChapter, "Indexers", "1", null, true);
            var scrapeId = new SourceId<Chapter>(scrapeChapter, "WeebCentral", "2", null, true);
            ctx.ChapterSourceIds.AddRange(torrentId, scrapeId);
            await ctx.SaveChangesAsync();
            return (manga.Key, torrentId.Key, scrapeId.Key);
        });

        var response = await App.CreateClient().DeleteAsync($"/v2/Series/{seriesId}");
        response.EnsureSuccessStatusCode();

        Assert.Contains(torrentKey, _downloadClient.Removed);
        Assert.DoesNotContain(scrapeKey, _downloadClient.Removed);
    }

    // Connector-name lookups are case-insensitive everywhere else; the torrent-tag filter must agree.
    [Fact]
    public async Task DeletingASeries_MatchesTorrentSourcesCaseInsensitively()
    {
        (string seriesId, string torrentKey) = await App.WithSeriesContext(async ctx =>
        {
            var manga = new Series("Preacher", "", "", SeriesReleaseStatus.Completed, [], [], [], []);
            ctx.Series.Add(manga);
            var chapter = new Chapter(manga, "1", null, null);
            ctx.Chapters.Add(chapter);
            var sourceId = new SourceId<Chapter>(chapter, "INDEXERS", "1", null, true);
            ctx.ChapterSourceIds.Add(sourceId);
            await ctx.SaveChangesAsync();
            return (manga.Key, sourceId.Key);
        });

        var response = await App.CreateClient().DeleteAsync($"/v2/Series/{seriesId}");
        response.EnsureSuccessStatusCode();

        Assert.Contains(torrentKey, _downloadClient.Removed);
    }
}
