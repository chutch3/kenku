using API.Schema.ActionsContext;
using API.Schema.SeriesContext;
using API;
using API.Platform;
using API.Jobs;
using API.Sources;
using API.Catalog;
using API.Catalog.Dtos;
using API.Chapters.Dtos;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using Chapter = API.Schema.SeriesContext.Chapter;
using ConnectorId = API.Schema.SeriesContext.SourceId<API.Schema.SeriesContext.Series>;

namespace API.Tests.Unit.Catalog;

public class SeriesControllerTests
{
    private static API.Catalog.SeriesService CreateSeriesService(IEnumerable<API.Sources.SeriesSource> connectors)
    {
        var settings = new KenkuSettings();
        var store = new InMemoryJobStore();
        var clock = new SystemClock();
        return new API.Catalog.SeriesService(new SourceRegistry(connectors), store, clock, new SeriesJobs(store, clock, settings),
            new RunningJobRegistry(), []);
    }

    private (SeriesContext, ActionsContext) CreateContexts()
    {
        var mangaOptions = new DbContextOptionsBuilder<SeriesContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var actionsOptions = new DbContextOptionsBuilder<ActionsContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return (new SeriesContext(mangaOptions), new ActionsContext(actionsOptions));
    }

    private static SeriesController CreateController(
        SeriesContext ctx, 
        ActionsContext actionsCtx, 
        IEnumerable<API.Sources.SeriesSource>? connectors = null)
    {
        var settings = new KenkuSettings { AppData = Path.GetTempPath() };
        var connectorsList = connectors ?? Enumerable.Empty<API.Sources.SeriesSource>();
        var controller = new SeriesController(ctx, actionsCtx, settings, new SourceRegistry(connectorsList));
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext()
        };
        return controller;
    }

    private static API.Schema.SeriesContext.Series MakeTestSeries(string name, string coverUrl = "http://example.com/img.jpg")
        => new(name, "", coverUrl, SeriesReleaseStatus.Continuing, [], [], [], []);

    [Fact]
    public async Task GetAllManga_ExcludesSearchOnlyManga()
    {
        var (ctx, actionsCtx) = CreateContexts();
        ctx.Series.Add(MakeTestSeries("SearchResult"));
        await ctx.SaveChangesAsync();

        var result = await CreateController(ctx, actionsCtx).GetAllSeries();

        var ok = Assert.IsType<Ok<List<MinimalSeries>>>(result.Result);
        Assert.Empty(ok.Value!);
    }

    [Fact]
    public async Task ChangeLibrary_AddsUntrackedMangaWhenConnectorInfoProvided()
    {
        var (ctx, actionsCtx) = CreateContexts();
        var library = new API.Schema.SeriesContext.FileLibrary(Path.GetTempPath(), "TestLib");
        ctx.FileLibraries.Add(library);
        await ctx.SaveChangesAsync();

        var manga = MakeTestSeries("New Series");
        var connectorId = new ConnectorId(manga, "MangaDex", "ext-id", null);

        var mockConnector = new Mock<API.Sources.SeriesSource>("MangaDex", new[] { "en" }, new[] { "mangadex.org" }, "icon.png", new KenkuSettings());
        mockConnector.Setup(c => c.GetSeriesFromId("ext-id")).ReturnsAsync((manga, connectorId));

        var controller = CreateController(ctx, actionsCtx, [mockConnector.Object]);
        var seriesService = CreateSeriesService([mockConnector.Object]);

        var result = await controller.ChangeLibrary(manga.Key, library.Key, seriesService, "MangaDex", "ext-id");

        Assert.IsType<Ok>(result.Result);
        var mangaInDb = await ctx.Series.FirstOrDefaultAsync(m => m.Key == manga.Key);
        Assert.NotNull(mangaInDb);
        Assert.True(mangaInDb.IsTracked);
        Assert.Equal(library.Key, mangaInDb.LibraryId);
    }

    [Fact]
    public async Task ChangeLibrary_SeedsTheProvidedCover_AsAUserChoiceThatOutranksTheConnector()
    {
        var (ctx, actionsCtx) = CreateContexts();
        var library = new API.Schema.SeriesContext.FileLibrary(Path.GetTempPath(), "TestLib");
        ctx.FileLibraries.Add(library);
        await ctx.SaveChangesAsync();

        // The connector supplies its own cover, but the user added from Discover seeing a different one —
        // that feed cover must win and stick (User rank), so the cover doesn't swap on the first sync.
        var manga = MakeTestSeries("New Series", "https://connector/cover.jpg");
        var connectorId = new ConnectorId(manga, "MangaDex", "ext-id", null);
        var mockConnector = new Mock<API.Sources.SeriesSource>("MangaDex", new[] { "en" }, new[] { "mangadex.org" }, "icon.png", new KenkuSettings());
        mockConnector.Setup(c => c.GetSeriesFromId("ext-id")).ReturnsAsync((manga, connectorId));

        var controller = CreateController(ctx, actionsCtx, [mockConnector.Object]);
        var seriesService = CreateSeriesService([mockConnector.Object]);

        var result = await controller.ChangeLibrary(manga.Key, library.Key, seriesService, "MangaDex", "ext-id",
            coverUrl: "https://discover/feed-cover.jpg");

        Assert.IsType<Ok>(result.Result);
        var mangaInDb = await ctx.Series.FirstOrDefaultAsync(m => m.Key == manga.Key);
        Assert.NotNull(mangaInDb);
        Assert.Equal("https://discover/feed-cover.jpg", mangaInDb.CoverUrl);
        Assert.Equal(CoverSource.User, mangaInDb.CoverSource);
    }

    [Fact]
    public async Task ChangeLibrary_AppliesTheChosenLibraryLayout()
    {
        var (ctx, actionsCtx) = CreateContexts();
        var library = new API.Schema.SeriesContext.FileLibrary(Path.GetTempPath(), "TestLib");
        ctx.FileLibraries.Add(library);
        await ctx.SaveChangesAsync();

        var manga = MakeTestSeries("New Series");
        var connectorId = new ConnectorId(manga, "MangaDex", "ext-id", null);
        var mockConnector = new Mock<API.Sources.SeriesSource>("MangaDex", new[] { "en" }, new[] { "mangadex.org" }, "icon.png", new KenkuSettings());
        mockConnector.Setup(c => c.GetSeriesFromId("ext-id")).ReturnsAsync((manga, connectorId));

        var controller = CreateController(ctx, actionsCtx, [mockConnector.Object]);
        var seriesService = CreateSeriesService([mockConnector.Object]);

        var result = await controller.ChangeLibrary(manga.Key, library.Key, seriesService, "MangaDex", "ext-id",
            layout: LibraryLayout.VolumeFolder);

        Assert.IsType<Ok>(result.Result);
        var mangaInDb = await ctx.Series.FirstOrDefaultAsync(m => m.Key == manga.Key);
        Assert.NotNull(mangaInDb);
        Assert.Equal(LibraryLayout.VolumeFolder, mangaInDb.LibraryLayout);
    }
}
