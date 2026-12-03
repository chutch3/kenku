using API.Schema.SeriesContext;
using API;
using API.Sources;
using API.Sources.Comics;
using API.Sources.Manga;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace API.Tests.Unit.Sources;

public class GlobalTests
{
    private static Mock<SeriesSource> Connector(KenkuSettings settings, string name, ContentType contentType,
        API.Sources.AcquisitionKind kind, string resultName)
    {
        var mock = new Mock<SeriesSource>(name, new[] { "en" }, new[] { name + ".test" }, "icon", settings);
        var manga = new Series(resultName, "Desc", "url", SeriesReleaseStatus.Continuing, [], [], [], []);
        var id = new SourceId<Series>(manga, mock.Object, name + "-id", "url");
        mock.Setup(c => c.SearchSeries(It.IsAny<string>())).ReturnsAsync([(manga, id)]);
        mock.Setup(c => c.ContentType).Returns(contentType);
        mock.Setup(c => c.Kind).Returns(kind);
        mock.Object.Enabled = true;
        return mock;
    }

    [Fact]
    public async Task SearchMangaScoped_FiltersByContentTypeAndSkipsTorrents()
    {
        var settings = new KenkuSettings { DownloadLanguage = "en" };
        var services = new ServiceCollection();
        services.AddSingleton(Connector(settings, "WeebCentral", ContentType.Manga, API.Sources.AcquisitionKind.ImageList, "Manga hit").Object);
        services.AddSingleton(Connector(settings, "GetComics", ContentType.Comic, API.Sources.AcquisitionKind.DirectArchive, "Comic hit").Object);
        services.AddSingleton(Connector(settings, "Indexers", ContentType.Comic, API.Sources.AcquisitionKind.Torrent, "Torrent hit").Object);
        var global = new Global(settings, services.AddSingleton<SourceRegistry>().BuildServiceProvider());

        var mangaOnly = await global.SearchSeriesScoped("q", ContentType.Manga, includeTorrents: false);
        var comicsNoTorrents = await global.SearchSeriesScoped("q", ContentType.Comic, includeTorrents: false);
        var everything = await global.SearchSeriesScoped("q", null, includeTorrents: true);

        Assert.Equal("Manga hit", Assert.Single(mangaOnly).Item1.Name);
        Assert.Equal("Comic hit", Assert.Single(comicsNoTorrents).Item1.Name);
        Assert.Equal(3, everything.Length);
    }

    [Fact]
    public async Task SearchMangaScoped_KeepsOtherSourcesResultsWhenOneSourceThrows()
    {
        // A blocked or broken source fails its own search loudly; that must cost only its own results,
        // not the whole all-sources search.
        var settings = new KenkuSettings { DownloadLanguage = "en" };
        var services = new ServiceCollection();
        var broken = Connector(settings, "Broken", ContentType.Manga, API.Sources.AcquisitionKind.ImageList, "unused");
        broken.Setup(c => c.SearchSeries(It.IsAny<string>())).ThrowsAsync(new HttpRequestException("captcha_required"));
        services.AddSingleton(broken.Object);
        services.AddSingleton(Connector(settings, "WeebCentral", ContentType.Manga, API.Sources.AcquisitionKind.ImageList, "Manga hit").Object);
        var global = new Global(settings, services.AddSingleton<SourceRegistry>().BuildServiceProvider());

        var results = await global.SearchSeriesScoped("q", null, includeTorrents: true);

        Assert.Equal("Manga hit", Assert.Single(results).Item1.Name);
    }

    [Fact]
    public async Task SearchManga_DropsSourcesThatCannotServeTheDownloadLanguage()
    {
        var settings = new KenkuSettings { DownloadLanguage = "en" };
        var services = new ServiceCollection();

        // Italian-only source: with the download language English it must be skipped entirely (not just
        // sorted lower) so it adds no noise.
        var mockItConnector = new Mock<SeriesSource>("Mangaworld", new[] { "it" }, new[] { "mangaworld.mx" }, "icon", settings);
        var mangaIt = new Series("Dan Da Dan IT", "Desc", "url", SeriesReleaseStatus.Continuing, [], [], [], []);
        var idIt = new SourceId<Series>(mangaIt, mockItConnector.Object, "it-id", "url");
        mockItConnector.Setup(c => c.SearchSeries(It.IsAny<string>())).ReturnsAsync([(mangaIt, idIt)]);
        mockItConnector.Object.Enabled = true;

        var mockEnConnector = new Mock<SeriesSource>("WeebCentral", new[] { "en" }, new[] { "weebcentral.com" }, "icon", settings);
        var mangaEn = new Series("Dan Da Dan EN", "Desc", "url", SeriesReleaseStatus.Continuing, [], [], [], []);
        var idEn = new SourceId<Series>(mangaEn, mockEnConnector.Object, "en-id", "url");
        mockEnConnector.Setup(c => c.SearchSeries(It.IsAny<string>())).ReturnsAsync([(mangaEn, idEn)]);
        mockEnConnector.Object.Enabled = true;

        services.AddSingleton(mockItConnector.Object);
        services.AddSingleton(mockEnConnector.Object);

        var sp = services.AddSingleton<SourceRegistry>().BuildServiceProvider();
        var global = new Global(settings, sp);

        var results = await global.SearchSeries("Dan Da Dan");

        Assert.Equal("Dan Da Dan EN", Assert.Single(results).Item1.Name);
        mockItConnector.Verify(c => c.SearchSeries(It.IsAny<string>()), Times.Never);
    }
}
