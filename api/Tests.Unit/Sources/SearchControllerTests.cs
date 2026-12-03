using System.Reflection;
using API.Schema.SeriesContext;
using API;
using API.Platform;
using API.Jobs;
using API.Sources;
using API.Sources.Manga;
using API.Catalog;
using API.Catalog.Dtos;
using API.Chapters;
using API.Chapters.Dtos;
using Moq;
using SeriesDto = API.Catalog.Dtos.Series;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SchemaSeries = API.Schema.SeriesContext.Series;
using SchemaConnectorId = API.Schema.SeriesContext.SourceId<API.Schema.SeriesContext.Series>;

namespace API.Tests.Unit.Sources;

public class SearchControllerTests
{
    private SeriesContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<SeriesContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new SeriesContext(options);
    }

    private static SearchController CreateController(
        SeriesContext ctx,
        Func<string, string, (SchemaSeries, SchemaConnectorId)?>? connectorLookup = null)
    {
        var connectors = Enumerable.Empty<API.Sources.SeriesSource>();
        var controller = new SearchController(ctx, new SourceRegistry(connectors), connectorLookup ?? ((_, _) => null));
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext()
        };
        return controller;
    }

    private static SchemaSeries MakeTestSeries(string name, string coverUrl = "http://example.com/cover.jpg")
        => new(name, "A description", coverUrl, SeriesReleaseStatus.Continuing, [], [], [], []);

    private static SchemaConnectorId MakeConnectorId(SchemaSeries manga, string connectorName, string idOnSite)
        => new(manga, connectorName, idOnSite, null, false);

    /// <summary>A "Global" connector that resolves a URL to a fixed series — enough to drive GetSeriesFromUrl.</summary>
    private sealed class FakeGlobalConnector(KenkuSettings settings, (SchemaSeries, SchemaConnectorId)? result)
        : API.Sources.SeriesSource("Global", ["en"], ["x.com"], "icon", settings)
    {
        public override AcquisitionKind Kind => AcquisitionKind.ImageList;
        public override Task<(SchemaSeries, SchemaConnectorId)[]> SearchSeries(string mangaSearchName) => throw new NotSupportedException();
        public override Task<(SchemaSeries, SchemaConnectorId)?> GetSeriesFromUrl(string url) => Task.FromResult(result);
        public override Task<(SchemaSeries, SchemaConnectorId)?> GetSeriesFromId(string mangaIdOnSite) => throw new NotSupportedException();
        public override Task<(API.Schema.SeriesContext.Chapter, API.Schema.SeriesContext.SourceId<API.Schema.SeriesContext.Chapter>)[]> GetChapters(SchemaConnectorId seriesId, string? language = null) => throw new NotSupportedException();
        internal override Task<string[]> GetChapterImageUrls(API.Schema.SeriesContext.SourceId<API.Schema.SeriesContext.Chapter> chapterId) => throw new NotSupportedException();
    }

    [Fact]
    public async Task GetMangaFromUrl_EnqueuesChapterSync_SoAddedSeriesGetChaptersImmediately()
    {
        using var ctx = CreateContext();
        var manga = MakeTestSeries("I Am a Hero");
        var connectorId = MakeConnectorId(manga, "MangaDex", "ff5ef336");
        var settings = new KenkuSettings { AppData = Path.Combine(Path.GetTempPath(), "kenku-search-" + Guid.NewGuid().ToString("N")) };
        var controller = new SearchController(ctx, new SourceRegistry([new FakeGlobalConnector(settings, (manga, connectorId))]))
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        var store = new InMemoryJobStore();

        await controller.GetSeriesFromUrl("http://mangadex.org/title/ff5ef336", new SeriesJobs(store, new SystemClock(), settings));

        var jobs = await store.GetAllAsync();
        Assert.Contains(jobs, j => j.Type == SyncSeriesChaptersHandler.Type);
    }

    [Fact]
    public async Task GetMangaFromConnector_KnownConnectorAndId_ReturnsMangaDto()
    {
        using var ctx = CreateContext();
        var manga = MakeTestSeries("Berserk");
        var connectorId = MakeConnectorId(manga, "MangaDex", "berserk-id-123");

        (SchemaSeries, SchemaConnectorId)? Lookup(string connectorName, string id)
        {
            if (connectorName == "MangaDex" && id == "berserk-id-123")
                return (manga, connectorId);
            return null;
        }

        var result = await CreateController(ctx, Lookup).GetSeriesFromSource("MangaDex", "berserk-id-123");

        var ok = Assert.IsType<Ok<SeriesDto>>(result.Result);
        Assert.Equal("Berserk", ok.Value!.Name);
        var dtoId = Assert.Single(ok.Value.SourceIds);
        Assert.Equal("berserk-id-123", dtoId.IdOnConnectorSite);
    }

    [Fact]
    public async Task GetMangaFromConnector_UnknownId_ReturnsNotFound()
    {
        using var ctx = CreateContext();

        var result = await CreateController(ctx).GetSeriesFromSource("MangaDex", "does-not-exist");

        Assert.IsType<NotFound<string>>(result.Result);
    }

    [Fact]
    public async Task GetMangaFromConnector_DoesNotPersistMangaToDatabase()
    {
        using var ctx = CreateContext();
        var manga = MakeTestSeries("Berserk");
        var connectorId = MakeConnectorId(manga, "MangaDex", "berserk-id-123");

        var result = await CreateController(ctx, (_, _) => (manga, connectorId))
            .GetSeriesFromSource("MangaDex", "berserk-id-123");

        Assert.IsType<Ok<SeriesDto>>(result.Result);
        Assert.Equal(0, await ctx.Series.CountAsync());
    }

    [Fact]
    public async Task GetMangaFromConnector_IdContainingSlash_ReturnsMangaDto()
    {
        // IDs like "2003/one-punch-man" must work; routing must accept ConnectorSeriesId as a query param
        // so that ASP.NET Core doesn't reject the encoded slash (%2F) in a path segment.
        using var ctx = CreateContext();
        var manga = MakeTestSeries("One Punch Man");
        var connectorId = MakeConnectorId(manga, "Mangaworld", "2003/one-punch-man");

        var result = await CreateController(ctx, (_, id) => id == "2003/one-punch-man" ? (manga, connectorId) : null)
            .GetSeriesFromSource("Mangaworld", "2003/one-punch-man");

        var ok = Assert.IsType<Ok<SeriesDto>>(result.Result);
        Assert.Equal("One Punch Man", ok.Value!.Name);
    }

    [Fact]
    public async Task GetMangaFromConnector_ConnectorMangaIdIsFromQueryParameter()
    {
        // Verifies the routing fix: ConnectorSeriesId must be a query param so that
        // IDs containing slashes (e.g. "2003/one-punch-man") are not rejected by ASP.NET Core routing.
        var method = typeof(SearchController).GetMethod(nameof(SearchController.GetSeriesFromSource));
        Assert.NotNull(method);
        var param = method!.GetParameters().Single(p => p.Name == "ConnectorSeriesId");
        Assert.True(
            param.GetCustomAttributes(typeof(FromQueryAttribute), inherit: false).Length > 0,
            "ConnectorSeriesId must be decorated with [FromQuery] to allow slash-containing IDs");
    }

    [Fact]
    public async Task SearchManga_ReturnsCoverUrl()
    {
        using var ctx = CreateContext();
        var manga = MakeTestSeries("One Punch Man", "http://example.com/opm.jpg");
        var connectorId = MakeConnectorId(manga, "MangaDex", "opm-id");

        var mockConnector = new Mock<API.Sources.SeriesSource>("MangaDex", new[] { "en" }, new[] { "mangadex.org" }, "icon.png", new KenkuSettings());
        mockConnector.Setup(c => c.SearchSeries(It.IsAny<string>())).ReturnsAsync([(manga, connectorId)]);
        // Enabled is true by default, and Name is set in constructor.

        var connectors = new[] { mockConnector.Object };
        var controller = new SearchController(ctx, new SourceRegistry(connectors));
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        var result = await controller.SearchSeries("MangaDex", "one punch man");

        var ok = Assert.IsType<Ok<List<MinimalSeries>>>(result.Result);
        var searchResult = Assert.Single(ok.Value!);
        Assert.Equal("http://example.com/opm.jpg", searchResult.CoverUrl);
    }

    [Fact]
    public async Task SearchManga_WithScope_SearchesOnlyMatchingConnectorsThroughGlobal()
    {
        using var ctx = CreateContext();
        var settings = new KenkuSettings { DownloadLanguage = "en" };

        var mangaSource = new Mock<API.Sources.SeriesSource>("WeebCentral", new[] { "en" }, new[] { "weebcentral.com" }, "i", settings);
        var manga = MakeTestSeries("Manga hit");
        mangaSource.Setup(c => c.SearchSeries(It.IsAny<string>())).ReturnsAsync([(manga, MakeConnectorId(manga, "WeebCentral", "id1"))]);
        mangaSource.Setup(c => c.ContentType).Returns(ContentType.Manga);
        mangaSource.Setup(c => c.Kind).Returns(AcquisitionKind.ImageList);

        var torrentSource = new Mock<API.Sources.SeriesSource>("Indexers", new[] { "en" }, new[] { "" }, "i", settings);
        var torrentHit = MakeTestSeries("Torrent hit");
        torrentSource.Setup(c => c.SearchSeries(It.IsAny<string>())).ReturnsAsync([(torrentHit, MakeConnectorId(torrentHit, "Indexers", "id2"))]);
        torrentSource.Setup(c => c.ContentType).Returns(ContentType.Comic);
        torrentSource.Setup(c => c.Kind).Returns(AcquisitionKind.Torrent);

        var services = new ServiceCollection();
        services.AddSingleton(mangaSource.Object);
        services.AddSingleton(torrentSource.Object);
        var global = new Global(settings, services.AddSingleton<SourceRegistry>().BuildServiceProvider());

        var controller = new SearchController(ctx, new SourceRegistry([global, mangaSource.Object, torrentSource.Object]));
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        var result = await controller.SearchSeries("Global", "q", ContentType.Manga, includeTorrents: false);

        var ok = Assert.IsType<Ok<List<MinimalSeries>>>(result.Result);
        Assert.Equal("Manga hit", Assert.Single(ok.Value!).Name);
        torrentSource.Verify(c => c.SearchSeries(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task SearchManga_Global_CollapsesTheSameSeriesAcrossSources_IntoOneRowWithEverySource()
    {
        using var ctx = CreateContext();
        var settings = new KenkuSettings { DownloadLanguage = "en" };

        // Both sources return a series with the same name → same Series.Key. The user should see one row,
        // not a duplicate per source, with both sources attached so either can be picked.
        var weeb = new Mock<API.Sources.SeriesSource>("WeebCentral", new[] { "en" }, new[] { "weebcentral.com" }, "i", settings);
        var fromWeeb = MakeTestSeries("Naruto");
        weeb.Setup(c => c.SearchSeries(It.IsAny<string>())).ReturnsAsync([(fromWeeb, MakeConnectorId(fromWeeb, "WeebCentral", "w1"))]);
        weeb.Setup(c => c.ContentType).Returns(ContentType.Manga);
        weeb.Setup(c => c.Kind).Returns(AcquisitionKind.ImageList);

        var dex = new Mock<API.Sources.SeriesSource>("MangaDex", new[] { "en" }, new[] { "mangadex.org" }, "i", settings);
        var fromDex = MakeTestSeries("Naruto");
        dex.Setup(c => c.SearchSeries(It.IsAny<string>())).ReturnsAsync([(fromDex, MakeConnectorId(fromDex, "MangaDex", "d1"))]);
        dex.Setup(c => c.ContentType).Returns(ContentType.Manga);
        dex.Setup(c => c.Kind).Returns(AcquisitionKind.ImageList);

        var services = new ServiceCollection();
        services.AddSingleton(weeb.Object);
        services.AddSingleton(dex.Object);
        var global = new Global(settings, services.AddSingleton<SourceRegistry>().BuildServiceProvider());

        var controller = new SearchController(ctx, new SourceRegistry([global, weeb.Object, dex.Object]));
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        var result = await controller.SearchSeries("Global", "naruto");

        var ok = Assert.IsType<Ok<List<MinimalSeries>>>(result.Result);
        var single = Assert.Single(ok.Value!);
        Assert.Equal("Naruto", single.Name);
        Assert.Equal(2, single.SourceIds.Count());
        Assert.Contains(single.SourceIds, s => s.SeriesSourceName == "WeebCentral");
        Assert.Contains(single.SourceIds, s => s.SeriesSourceName == "MangaDex");
    }

    [Fact]
    public async Task SearchManga_Global_DropsSourcesThatCannotServeTheDownloadLanguage()
    {
        using var ctx = CreateContext();
        var settings = new KenkuSettings { DownloadLanguage = "en" };

        var english = new Mock<API.Sources.SeriesSource>("WeebCentral", new[] { "en" }, new[] { "weebcentral.com" }, "i", settings);
        var enHit = MakeTestSeries("English Hit");
        english.Setup(c => c.SearchSeries(It.IsAny<string>())).ReturnsAsync([(enHit, MakeConnectorId(enHit, "WeebCentral", "e1"))]);
        english.Setup(c => c.ContentType).Returns(ContentType.Manga);
        english.Setup(c => c.Kind).Returns(AcquisitionKind.ImageList);

        // Mangaworld only serves Italian — with the download language English it should never be queried.
        var italian = new Mock<API.Sources.SeriesSource>("Mangaworld", new[] { "it" }, new[] { "mangaworld.test" }, "i", settings);
        var itHit = MakeTestSeries("Italian Hit");
        italian.Setup(c => c.SearchSeries(It.IsAny<string>())).ReturnsAsync([(itHit, MakeConnectorId(itHit, "Mangaworld", "i1"))]);
        italian.Setup(c => c.ContentType).Returns(ContentType.Manga);
        italian.Setup(c => c.Kind).Returns(AcquisitionKind.ImageList);

        var services = new ServiceCollection();
        services.AddSingleton(english.Object);
        services.AddSingleton(italian.Object);
        var global = new Global(settings, services.AddSingleton<SourceRegistry>().BuildServiceProvider());

        var controller = new SearchController(ctx, new SourceRegistry([global, english.Object, italian.Object]));
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        var result = await controller.SearchSeries("Global", "q", ContentType.Manga);

        var ok = Assert.IsType<Ok<List<MinimalSeries>>>(result.Result);
        Assert.Equal("English Hit", Assert.Single(ok.Value!).Name);
        italian.Verify(c => c.SearchSeries(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task SearchManga_WithScope_ReturnsEmptyForAMismatchedSingleConnector()
    {
        using var ctx = CreateContext();
        var torrentSource = new Mock<API.Sources.SeriesSource>("Indexers", new[] { "en" }, new[] { "" }, "i", new KenkuSettings());
        torrentSource.Setup(c => c.ContentType).Returns(ContentType.Comic);
        torrentSource.Setup(c => c.Kind).Returns(AcquisitionKind.Torrent);

        var controller = new SearchController(ctx, new SourceRegistry([torrentSource.Object]));
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        var result = await controller.SearchSeries("Indexers", "q", ContentType.Comic, includeTorrents: false);

        var ok = Assert.IsType<Ok<List<MinimalSeries>>>(result.Result);
        Assert.Empty(ok.Value!);
        torrentSource.Verify(c => c.SearchSeries(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task GetMangaFromConnector_ExistingTrackedManga_ReturnsRealFileLibraryId()
    {
        using var ctx = CreateContext();
        var library = new API.Schema.SeriesContext.FileLibrary("/manga", "Main Lib");
        ctx.FileLibraries.Add(library);
        
        var manga = MakeTestSeries("One Piece");
        manga.Library = library;
        manga.IsTracked = true;
        ctx.Series.Add(manga);
        
        var connectorId = new SchemaConnectorId(manga, "MangaDex", "op-123", "http://op.com", false);
        ctx.SeriesSourceIds.Add(connectorId);
        await ctx.SaveChangesAsync();

        var result = await CreateController(ctx, (_, _) => (manga, connectorId))
            .GetSeriesFromSource("MangaDex", "op-123");

        var ok = Assert.IsType<Ok<SeriesDto>>(result.Result);
        Assert.Equal(library.Key, ok.Value!.FileLibraryId);
        Assert.Equal(manga.Key, ok.Value.Key);
    }

    [Fact]
    public async Task SearchManga_ExistingTrackedManga_ReturnsRealFileLibraryId()
    {
        using var ctx = CreateContext();
        var library = new API.Schema.SeriesContext.FileLibrary("/manga", "Main Lib");
        ctx.FileLibraries.Add(library);
        
        var manga = MakeTestSeries("One Piece");
        manga.Library = library;
        manga.IsTracked = true;
        ctx.Series.Add(manga);
        
        var connectorId = new SchemaConnectorId(manga, "MangaDex", "op-123", "http://op.com", false);
        ctx.SeriesSourceIds.Add(connectorId);
        ctx.SaveChanges();

        var mockConnector = new Mock<API.Sources.SeriesSource>("MangaDex", new[] { "en" }, new[] { "mangadex.org" }, "icon.png", new KenkuSettings());
        mockConnector.Setup(c => c.SearchSeries(It.IsAny<string>())).ReturnsAsync([(manga, connectorId)]);

        var controller = CreateController(ctx);
        // We need to inject the mock connector. The CreateController helper doesn't support it well currently.
        // Let's manually create it.
        var connectors = new[] { mockConnector.Object };
        var searchController = new SearchController(ctx, new SourceRegistry(connectors), null);
        searchController.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };

        var result = await searchController.SearchSeries("MangaDex", "One Piece");

        var ok = Assert.IsType<Ok<List<MinimalSeries>>>(result.Result);
        var searchResult = Assert.Single(ok.Value!);
        Assert.Equal(library.Key, searchResult.FileLibraryId);
        Assert.Equal("en", searchResult.Language);
        Assert.Equal(manga.Key, searchResult.Key);
    }

    private static SearchController ConnectorController(SeriesContext ctx, API.Sources.SeriesSource connector) =>
        new(ctx, new SourceRegistry([connector])) { ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() } };

    [Fact]
    public async Task GetChaptersFromConnector_PreviewsTheLiveChapterList_WithoutSaving()
    {
        using var ctx = CreateContext();
        var manga = MakeTestSeries("Saga");
        var connectorId = MakeConnectorId(manga, "MangaDex", "saga-1");
        var ch1 = new API.Schema.SeriesContext.Chapter(manga, "1", 1, "Begins");
        var ch2 = new API.Schema.SeriesContext.Chapter(manga, "2", null, null);
        var mockConnector = new Mock<API.Sources.SeriesSource>("MangaDex", new[] { "en" }, new[] { "mangadex.org" }, "icon.png", new KenkuSettings());
        mockConnector.Setup(c => c.GetSeriesFromId("saga-1")).ReturnsAsync((manga, connectorId));
        mockConnector.Setup(c => c.GetChapters(It.IsAny<SchemaConnectorId>(), It.IsAny<string?>()))
            .ReturnsAsync([
                (ch1, new API.Schema.SeriesContext.SourceId<API.Schema.SeriesContext.Chapter>(ch1, "MangaDex", "c1", null)),
                (ch2, new API.Schema.SeriesContext.SourceId<API.Schema.SeriesContext.Chapter>(ch2, "MangaDex", "c2", null)),
            ]);

        var result = await ConnectorController(ctx, mockConnector.Object)
            .GetChaptersFromConnector("MangaDex", "saga-1", new KenkuSettings());

        var ok = Assert.IsType<Ok<List<ChapterPreview>>>(result.Result);
        Assert.Equal(2, ok.Value!.Count);
        Assert.Equal("1", ok.Value[0].ChapterNumber);
        Assert.Equal(1, ok.Value[0].VolumeNumber);
        Assert.Equal("Begins", ok.Value[0].Title);
        Assert.Empty(ctx.Chapters); // preview must not persist anything
    }

    [Fact]
    public async Task GetChaptersFromConnector_SurfacesAFailingSource_InsteadOfPretendingItIsEmpty()
    {
        using var ctx = CreateContext();
        var manga = MakeTestSeries("Saga");
        var connectorId = MakeConnectorId(manga, "MangaDex", "saga-1");
        var mockConnector = new Mock<API.Sources.SeriesSource>("MangaDex", new[] { "en" }, new[] { "mangadex.org" }, "icon.png", new KenkuSettings());
        mockConnector.Setup(c => c.GetSeriesFromId("saga-1")).ReturnsAsync((manga, connectorId));
        mockConnector.Setup(c => c.GetChapters(It.IsAny<SchemaConnectorId>(), It.IsAny<string?>()))
            .ThrowsAsync(new HttpRequestException("chapter list request failed: HTTP 404"));

        var result = await ConnectorController(ctx, mockConnector.Object)
            .GetChaptersFromConnector("MangaDex", "saga-1", new KenkuSettings());

        var error = Assert.IsType<InternalServerError<string>>(result.Result);
        Assert.Contains("404", error.Value);
    }

    [Fact]
    public async Task GetChaptersFromConnector_UnknownSeries_IsNotFound()
    {
        using var ctx = CreateContext();
        var mockConnector = new Mock<API.Sources.SeriesSource>("MangaDex", new[] { "en" }, new[] { "mangadex.org" }, "icon.png", new KenkuSettings());
        mockConnector.Setup(c => c.GetSeriesFromId(It.IsAny<string>())).ReturnsAsync((ValueTuple<SchemaSeries, SchemaConnectorId>?)null);

        var result = await ConnectorController(ctx, mockConnector.Object)
            .GetChaptersFromConnector("MangaDex", "nope", new KenkuSettings());

        Assert.IsType<NotFound<string>>(result.Result);
    }
}
