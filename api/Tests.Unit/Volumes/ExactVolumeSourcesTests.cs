using API.Schema.SeriesContext;
using API.Sources.Manga;
using API.Sources.Wikipedia;
using API.Volumes;
using Moq;
using Xunit;
using SchemaChapter = API.Schema.SeriesContext.Chapter;
using SchemaSeries = API.Schema.SeriesContext.Series;

namespace API.Tests.Unit.Volumes;

/// <summary>
/// Which MangaDex entry a series is read from, and how its volume map is applied: a confirmed or
/// auto-matched link wins, a MangaDex source id is the fallback, and there is never a blind title search.
/// </summary>
public class ExactVolumeSourcesTests
{
    private readonly Mock<IMangaDex> _mangaDex = new();
    private readonly Mock<IWikipediaClient> _wikipedia = new();

    public ExactVolumeSourcesTests() =>
        _wikipedia.Setup(w => w.GetVolumeMapAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<string, int>());

    private ExactVolumeSources Sources() => new(_mangaDex.Object, _wikipedia.Object);

    private void MapIs(string id, params (string chapter, int volume)[] map) =>
        _mangaDex.Setup(m => m.GetVolumeMapAsync(id, VolumeLanguages.EnglishThenAll, It.IsAny<CancellationToken>()))
            .ReturnsAsync(map.ToDictionary(x => x.chapter, x => x.volume));

    private static SchemaSeries Series(MetadataSourceStatus? status = null, string? externalId = null, string? mangaDexSourceId = null,
        string sourceName = "MangaDex")
    {
        var series = new SchemaSeries("Dandadan", "", "", SeriesReleaseStatus.Continuing, [], [], [], []);
        if (status is not null)
            series.MetadataSource!.Status = status.Value;
        series.MetadataSource!.ExternalId = externalId;
        if (mangaDexSourceId is not null)
            series.SourceIds.Add(new SourceId<SchemaSeries>(series, sourceName, mangaDexSourceId, null));
        return series;
    }

    private static List<SchemaChapter> Chapters(SchemaSeries series, params string[] numbers) =>
        numbers.Select(n => new SchemaChapter(series, n, null)).ToList();

    [Theory]
    [InlineData(MetadataSourceStatus.Confirmed)]
    [InlineData(MetadataSourceStatus.AutoMatched)]
    public async Task ATrustedExternalId_IsReadDirectly_AndItsVolumesApplyWithExactConfidence(MetadataSourceStatus status)
    {
        MapIs("ext-id", ("1", 1), ("2", 2));
        SchemaSeries series = Series(status, externalId: "ext-id");
        List<SchemaChapter> chapters = Chapters(series, "1", "2");

        await Sources().ApplyAsync(series, chapters, CancellationToken.None);

        Assert.Equal([1, 2], chapters.Select(c => c.VolumeNumber));
        Assert.All(chapters, c => Assert.Equal(MetadataConfidence.Exact, c.MetadataConfidence));
    }

    [Fact]
    public async Task ATrustedExternalId_WinsOverAMangaDexSourceId()
    {
        MapIs("ext-id", ("1", 4));
        SchemaSeries series = Series(MetadataSourceStatus.Confirmed, externalId: "ext-id", mangaDexSourceId: "source-id");
        List<SchemaChapter> chapters = Chapters(series, "1");

        await Sources().ApplyAsync(series, chapters, CancellationToken.None);

        Assert.Equal(4, chapters[0].VolumeNumber);
        _mangaDex.Verify(m => m.GetVolumeMapAsync("source-id", It.IsAny<VolumeLanguages>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(MetadataSourceStatus.Unlinked, "stale-id")]
    [InlineData(MetadataSourceStatus.NoMatch, "stale-id")]
    public async Task WithoutATrustedLink_TheMangaDexSourceIdIsUsed_MatchingTheNameIgnoringCase(MetadataSourceStatus? status, string? externalId)
    {
        MapIs("source-id", ("1", 3));
        SchemaSeries series = Series(status, externalId, mangaDexSourceId: "source-id", sourceName: "mangadex");
        List<SchemaChapter> chapters = Chapters(series, "1");

        await Sources().ApplyAsync(series, chapters, CancellationToken.None);

        Assert.Equal(3, chapters[0].VolumeNumber);
    }

    [Fact]
    public async Task WithNoLinkAndNoMangaDexSourceId_MangaDexIsNeverAsked()
    {
        SchemaSeries series = Series(sourceName: "Mangaworld", mangaDexSourceId: "other-site-id");
        List<SchemaChapter> chapters = Chapters(series, "1");

        await Sources().ApplyAsync(series, chapters, CancellationToken.None);

        Assert.Null(chapters[0].VolumeNumber);
        _mangaDex.Verify(m => m.GetVolumeMapAsync(It.IsAny<string>(), It.IsAny<VolumeLanguages>(), It.IsAny<CancellationToken>()), Times.Never);
        _mangaDex.Verify(m => m.SearchCandidatesAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task WhenMangaDexFails_NothingIsAssignedAndTheErrorIsAbsorbed()
    {
        _mangaDex.Setup(m => m.GetVolumeMapAsync(It.IsAny<string>(), It.IsAny<VolumeLanguages>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("down"));
        SchemaSeries series = Series(MetadataSourceStatus.Confirmed, externalId: "ext-id");
        List<SchemaChapter> chapters = Chapters(series, "1");

        await Sources().ApplyAsync(series, chapters, CancellationToken.None);

        Assert.Null(chapters[0].VolumeNumber);
    }

    [Fact]
    public async Task Wikipedia_FillsTheChaptersMangaDexLeavesOut_AndMangaDexWinsTheRest()
    {
        MapIs("ext-id", ("1", 1));
        _wikipedia.Setup(w => w.GetVolumeMapAsync("Dandadan", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<string, int> { ["1"] = 9, ["2"] = 2 });
        SchemaSeries series = Series(MetadataSourceStatus.Confirmed, externalId: "ext-id");
        List<SchemaChapter> chapters = Chapters(series, "1", "2");

        await Sources().ApplyAsync(series, chapters, CancellationToken.None);

        Assert.Equal([1, 2], chapters.Select(c => c.VolumeNumber));
        Assert.All(chapters, c => Assert.Equal(MetadataConfidence.Exact, c.MetadataConfidence));
    }

    [Fact]
    public async Task Wikipedia_IsConsultedEvenWhenMangaDexHasNoEntryForTheSeries()
    {
        _wikipedia.Setup(w => w.GetVolumeMapAsync("Dandadan", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<string, int> { ["1"] = 3 });
        SchemaSeries series = Series();
        List<SchemaChapter> chapters = Chapters(series, "1");

        await Sources().ApplyAsync(series, chapters, CancellationToken.None);

        Assert.Equal(3, chapters[0].VolumeNumber);
        _mangaDex.Verify(m => m.GetVolumeMapAsync(It.IsAny<string>(), It.IsAny<VolumeLanguages>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task WhenWikipediaFails_MangaDexVolumesStillApply()
    {
        MapIs("ext-id", ("1", 1));
        _wikipedia.Setup(w => w.GetVolumeMapAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("down"));
        SchemaSeries series = Series(MetadataSourceStatus.Confirmed, externalId: "ext-id");
        List<SchemaChapter> chapters = Chapters(series, "1");

        await Sources().ApplyAsync(series, chapters, CancellationToken.None);

        Assert.Equal(1, chapters[0].VolumeNumber);
    }

    [Fact]
    public async Task WhenMangaDexFails_WikipediaVolumesStillApply()
    {
        _mangaDex.Setup(m => m.GetVolumeMapAsync(It.IsAny<string>(), It.IsAny<VolumeLanguages>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("down"));
        _wikipedia.Setup(w => w.GetVolumeMapAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<string, int> { ["1"] = 5 });
        SchemaSeries series = Series(MetadataSourceStatus.Confirmed, externalId: "ext-id");
        List<SchemaChapter> chapters = Chapters(series, "1");

        await Sources().ApplyAsync(series, chapters, CancellationToken.None);

        Assert.Equal(5, chapters[0].VolumeNumber);
    }
}
