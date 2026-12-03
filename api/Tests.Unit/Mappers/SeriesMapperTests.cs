using System.Reflection;
using API.Catalog;
using API.Schema.SeriesContext;

namespace API.Tests.Unit.Mappers;

public class SeriesMapperTests
{
    private static Series PopulatedSeries()
    {
        Series series = new("series-key", "Dandadan", "Aliens and ghosts", "https://cdn/cover.jpg",
            SeriesReleaseStatus.Continuing, "Dandadan", 12.5f, "library-key", 2021, "ja")
        {
            Authors = [new Author("Yukinobu Tatsu")],
            SeriesTags = [new SeriesTag("Action"), new SeriesTag("Comedy")],
            Links = [new Link("MyAnimeList", "https://myanimelist.net/manga/1")],
            AltTitles = [new AltTitle("ja", "ダンダダン")],
            CoverFileNameInCache = "dandadan.jpg"
        };
        series.SourceIds =
        [
            new SourceId<Series>(series, "MangaDex", "md-id", "https://mangadex.org/title/md-id", true, "Group", "en")
        ];
        return series;
    }

    [Fact]
    public void ToDto_RenamesAndFlattensTheAggregate()
    {
        Series series = PopulatedSeries();

        Catalog.Dtos.Series dto = series.ToDto();

        Assert.Equal("series-key", dto.Key);
        Assert.Equal("Dandadan", dto.Name);
        Assert.Equal(12.5f, dto.IgnoreChaptersBefore);
        Assert.Equal(2021u, dto.Year);
        Assert.Equal("ja", dto.OriginalLanguage);
        Assert.Equal("library-key", dto.FileLibraryId);
        Assert.Equal("dandadan.jpg", dto.CoverFileName);
        Assert.Equal(["Yukinobu Tatsu"], dto.Authors.Select(a => a.Name));
        Assert.Equal(["Action", "Comedy"], dto.Tags);
        Assert.Equal([("MyAnimeList", "https://myanimelist.net/manga/1")], dto.Links.Select(l => (l.Provider, l.Url)));
        Assert.Equal([("ja", "ダンダダン")], dto.AltTitles.Select(a => (a.Language, a.Title)));
    }

    [Fact]
    public void ToDto_WithSourceIds_UsesThoseInsteadOfTheEntitys()
    {
        Series series = PopulatedSeries();
        Catalog.Dtos.SourceId<Catalog.Dtos.Series> fromConnector =
            new("k", "Comix", "series-key", "comix-id", null, false);

        Catalog.Dtos.Series dto = series.ToDto([fromConnector]);

        Assert.Equal([fromConnector], dto.SourceIds);
    }

    [Fact]
    public void ToDto_WithoutALibrary_HasNoFileLibraryId()
    {
        Series series = new("series-key", "Name", "", "", SeriesReleaseStatus.Unreleased, "Name", 0f, null, null, null)
        {
            Authors = [], SeriesTags = [], Links = [], AltTitles = [], SourceIds = []
        };

        Catalog.Dtos.Series dto = series.ToDto();

        Assert.Null(dto.FileLibraryId);
        Assert.Null(dto.CoverFileName);
    }

    [Fact]
    public void ToMinimalDto_ReportsTheOriginalLanguageAsLanguage()
    {
        Catalog.Dtos.MinimalSeries dto = PopulatedSeries().ToMinimalDto();

        Assert.Equal("ja", dto.Language);
        Assert.Equal("library-key", dto.FileLibraryId);
        Assert.Equal("https://cdn/cover.jpg", dto.CoverUrl);
        Assert.Equal("dandadan.jpg", dto.CoverFileName);
    }

    [Fact]
    public void SourceId_CarriesEverySourceField()
    {
        Series series = PopulatedSeries();

        Catalog.Dtos.SourceId<Catalog.Dtos.Series> dto = series.SourceIds.Single().ToDto();

        Assert.Equal("MangaDex", dto.SeriesSourceName);
        Assert.Equal("series-key", dto.ObjId);
        Assert.Equal("md-id", dto.IdOnConnectorSite);
        Assert.Equal("https://mangadex.org/title/md-id", dto.WebsiteUrl);
        Assert.True(dto.UseForDownload);
        Assert.Equal("Group", dto.ScanGroup);
        Assert.Equal("en", dto.Language);
    }

    [Fact]
    public void ToDto_LeavesNoDtoPropertyUnmapped()
    {
        Catalog.Dtos.Series dto = PopulatedSeries().ToDto();

        string[] unmapped = typeof(Catalog.Dtos.Series).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.GetValue(dto) is null or "" or 0f or 0u)
            .Select(p => p.Name)
            .ToArray();

        Assert.Empty(unmapped);
    }
}
