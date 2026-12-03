using API.Tests;
using System.Net;
using API.Schema.ActionsContext;
using API.Schema.ActionsContext.Actions;
using API.Schema.SeriesContext;
using API;
using API.Platform.Http;
using API.Sources;
using API.Catalog.Covers;
using Microsoft.EntityFrameworkCore;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Xunit;

namespace API.Tests.Unit.Catalog.Covers;

public class CoverDownloadServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "kenku-coversvc-" + Guid.NewGuid().ToString("N"));
    private readonly KenkuSettings _settings;
    private readonly SeriesContext _seriesContext;
    private readonly ActionsContext _actionsContext;

    /// <summary>Minimal connector whose download client is backed by a faked HTTP boundary.</summary>
    public CoverDownloadServiceTests()
    {
        Directory.CreateDirectory(_root);
        _settings = new KenkuSettings { AppData = _root };
        _seriesContext = new SeriesContext(new DbContextOptionsBuilder<SeriesContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        _actionsContext = new ActionsContext(new DbContextOptionsBuilder<ActionsContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    }

    public void Dispose()
    {
        _seriesContext.Dispose();
        _actionsContext.Dispose();
        try { Directory.Delete(_root, recursive: true); } catch { /* best effort */ }
    }

    private int _coverRequests;
    private byte[] _served = TestImages.Jpeg();

    private FakeSeriesSource ConnectorServingJpeg(Func<string, (Series, SourceId<Series>)?>? seriesFromId = null)
    {
        var inner = new FakeHttpMessageHandler(_ =>
        {
            _coverRequests++;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(_served) };
        });
        var rateLimit = new RateLimitHandler(_settings, inner);
        return new FakeSeriesSource("Fake:Conn", _settings, httpRequester: new HttpRequester(rateLimit, _settings, new ChallengeSolverClient(_settings)),
            seriesFromId: seriesFromId);
    }

    private async Task<SourceId<Series>> SeedSource(bool useForDownload = true, string coverUrl = "https://example.com/img/cover.png")
    {
        var library = new FileLibrary(Path.Combine(_root, "lib"), "Lib");
        _seriesContext.FileLibraries.Add(library);
        var manga = new Series("Cover Series", "Desc", coverUrl, SeriesReleaseStatus.Continuing,
            [], [], [], [], library);
        _seriesContext.Series.Add(manga);
        var mcId = new SourceId<Series>(manga, "Fake:Conn", "site-id", "https://fake.com/x", useForDownload);
        _seriesContext.SeriesSourceIds.Add(mcId);
        await _seriesContext.SaveChangesAsync();
        return mcId;
    }

    [Fact]
    public async Task Download_CachesCover_SetsCoverFileNameAndRecordsAction()
    {
        var mcId = await SeedSource();
        var connector = ConnectorServingJpeg();

        await new CoverDownloadService(new SourceRegistry([connector]), _settings).DownloadAsync(_seriesContext, _actionsContext, mcId.Key, CancellationToken.None);

        var series = await _seriesContext.Series.FirstAsync();
        Assert.NotNull(series.CoverFileNameInCache);
        Assert.True(File.Exists(Path.Join(_settings.CoverImageCacheOriginal, series.CoverFileNameInCache)));
        Assert.Single(await _actionsContext.Actions.OfType<CoverDownloadedActionRecord>().ToListAsync());
    }

    [Fact]
    public async Task Download_WhenSourceIdNotFound_DoesNothing()
    {
        var connector = ConnectorServingJpeg();

        await new CoverDownloadService(new SourceRegistry([connector]), _settings).DownloadAsync(_seriesContext, _actionsContext, "missing-key", CancellationToken.None);

        Assert.Empty(await _actionsContext.Actions.ToListAsync());
    }

    [Fact]
    public async Task Download_WhenCoverUrlEmpty_DoesNothing()
    {
        // Indexer/torrent-sourced series have no cover URL — the job must skip cleanly, not throw an NRE.
        var mcId = await SeedSource(coverUrl: "");
        var connector = ConnectorServingJpeg();

        await new CoverDownloadService(new SourceRegistry([connector]), _settings).DownloadAsync(_seriesContext, _actionsContext, mcId.Key, CancellationToken.None);

        Assert.Null((await _seriesContext.Series.FirstAsync()).CoverFileNameInCache);
        Assert.Empty(await _actionsContext.Actions.ToListAsync());
    }

    [Fact]
    public async Task Download_WhenConnectorUnknown_DoesNothing()
    {
        var mcId = await SeedSource();

        await new CoverDownloadService(new SourceRegistry([]), _settings).DownloadAsync(_seriesContext, _actionsContext, mcId.Key, CancellationToken.None);

        Assert.Null((await _seriesContext.Series.FirstAsync()).CoverFileNameInCache);
        Assert.Empty(await _actionsContext.Actions.ToListAsync());
    }

    private static (Series, SourceId<Series>)? SourceAnswers(string coverUrl)
    {
        var fresh = new Series("Cover Series", "Desc", coverUrl, SeriesReleaseStatus.Continuing, [], [], [], []);
        return (fresh, new SourceId<Series>(fresh, "Fake:Conn", "site-id", "https://fake.com/x", true));
    }

    private async Task<string> CachedCoverPath(SourceId<Series> mcId)
    {
        await new CoverDownloadService(new SourceRegistry([ConnectorServingJpeg()]), _settings).DownloadAsync(_seriesContext, _actionsContext, mcId.Key, CancellationToken.None);
        return Path.Join(_settings.CoverImageCacheOriginal, (await _seriesContext.Series.FirstAsync()).CoverFileNameInCache);
    }

    [Fact]
    public async Task Refresh_TakesTheCoverTheSourceNowGives()
    {
        var mcId = await SeedSource(coverUrl: "https://old.example/cover.png");
        string oldFile = await CachedCoverPath(mcId);
        var connector = ConnectorServingJpeg(_ => SourceAnswers("https://new.example/cover.jpg"));

        await new CoverDownloadService(new SourceRegistry([connector]), _settings).DownloadAsync(_seriesContext, _actionsContext, mcId.Key, CancellationToken.None, refresh: true);

        var series = await _seriesContext.Series.FirstAsync();
        Assert.Equal("https://new.example/cover.jpg", series.CoverUrl);
        string newFile = Path.Join(_settings.CoverImageCacheOriginal, series.CoverFileNameInCache);
        Assert.NotEqual(oldFile, newFile);
        Assert.True(File.Exists(newFile));
    }

    [Fact]
    public async Task Refresh_ReplacesTheCachedCopy_EvenWhenTheUrlIsUnchanged()
    {
        var mcId = await SeedSource();
        string cached = await CachedCoverPath(mcId);
        await File.WriteAllBytesAsync(cached, [1, 2, 3]);
        var connector = ConnectorServingJpeg(_ => SourceAnswers("https://example.com/img/cover.png"));

        await new CoverDownloadService(new SourceRegistry([connector]), _settings).DownloadAsync(_seriesContext, _actionsContext, mcId.Key, CancellationToken.None, refresh: true);

        Assert.Equal(TestImages.Jpeg(), await File.ReadAllBytesAsync(cached));
    }

    [Fact]
    public async Task Refresh_KeepsAUserChosenCover_AndReDownloadsIt()
    {
        var mcId = await SeedSource();
        var series = await _seriesContext.Series.FirstAsync();
        series.SetCover("https://example.com/img/mine.png", CoverSource.User);
        await _seriesContext.SaveChangesAsync();
        string cached = await CachedCoverPath(mcId);
        await File.WriteAllBytesAsync(cached, [1, 2, 3]);
        var connector = ConnectorServingJpeg(_ => SourceAnswers("https://new.example/cover.jpg"));

        await new CoverDownloadService(new SourceRegistry([connector]), _settings).DownloadAsync(_seriesContext, _actionsContext, mcId.Key, CancellationToken.None, refresh: true);

        Assert.Equal("https://example.com/img/mine.png", (await _seriesContext.Series.FirstAsync()).CoverUrl);
        Assert.Equal(TestImages.Jpeg(), await File.ReadAllBytesAsync(cached));
    }

    [Fact]
    public async Task Refresh_StillReDownloadsTheStoredCover_WhenTheSourceLookupFails()
    {
        var mcId = await SeedSource();
        string cached = await CachedCoverPath(mcId);
        await File.WriteAllBytesAsync(cached, [1, 2, 3]);
        var connector = ConnectorServingJpeg(_ => throw new HttpRequestException("site down"));

        CoverOutcome outcome = await new CoverDownloadService(new SourceRegistry([connector]), _settings).DownloadAsync(_seriesContext, _actionsContext, mcId.Key, CancellationToken.None, refresh: true);

        Assert.Equal(CoverOutcome.Cached, outcome);
        Assert.Equal(TestImages.Jpeg(), await File.ReadAllBytesAsync(cached));
    }

    [Fact]
    public async Task Download_LeavesACachedCoverAlone_WithoutFetchingIt()
    {
        var mcId = await SeedSource();
        string cached = await CachedCoverPath(mcId);
        _coverRequests = 0;

        await new CoverDownloadService(new SourceRegistry([ConnectorServingJpeg()]), _settings).DownloadAsync(_seriesContext, _actionsContext, mcId.Key, CancellationToken.None);

        Assert.Equal(0, _coverRequests);
        Assert.Equal(cached, Path.Join(_settings.CoverImageCacheOriginal, (await _seriesContext.Series.FirstAsync()).CoverFileNameInCache));
    }

    [Fact]
    public async Task Refresh_CachesANewImageUnderANewName_EvenFromTheSameUrl()
    {
        var mcId = await SeedSource();
        string oldFile = await CachedCoverPath(mcId);
        _served = TestImages.Placeholder();
        var connector = ConnectorServingJpeg(_ => SourceAnswers("https://example.com/img/cover.png"));

        await new CoverDownloadService(new SourceRegistry([connector]), _settings).DownloadAsync(_seriesContext, _actionsContext, mcId.Key, CancellationToken.None, refresh: true);

        string newFile = Path.Join(_settings.CoverImageCacheOriginal, (await _seriesContext.Series.FirstAsync()).CoverFileNameInCache);
        Assert.NotEqual(oldFile, newFile);
        Assert.Equal(TestImages.Placeholder(), await File.ReadAllBytesAsync(newFile));
    }
}
