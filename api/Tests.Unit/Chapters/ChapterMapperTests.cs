using API.Schema.SeriesContext;
using API.Catalog;
using API.Chapters;

namespace API.Tests.Unit.Chapters;

public class ChapterMapperTests
{
    private static Chapter PopulatedChapter(int? volume)
    {
        Series series = new("series-key", "Name", "", "", SeriesReleaseStatus.Continuing, "Name", 0f, null, null, null);
        Chapter chapter = new("chapter-key", volume, "10.5", "A title", "Name/Ch 10.5.cbz", true, missingPageCount: 2)
        {
            ParentSeriesId = series.Key
        };
        chapter.SourceIds = [new SourceId<Chapter>(chapter, "MangaDex", "chapter-site-id", null, true)];
        return chapter;
    }

    [Fact]
    public void ToDto_RenamesVolumeNumberAndParentSeriesId()
    {
        API.Chapters.Dtos.Chapter dto = PopulatedChapter(3).ToDto();

        Assert.Equal("chapter-key", dto.Key);
        Assert.Equal("series-key", dto.SeriesId);
        Assert.Equal(3, dto.Volume);
        Assert.Equal("10.5", dto.ChapterNumber);
        Assert.Equal("A title", dto.Title);
        Assert.Equal("Name/Ch 10.5.cbz", dto.FileName);
        Assert.True(dto.Downloaded);
        Assert.Equal(2, dto.MissingPageCount);
    }

    [Fact]
    public void ToDto_KeepsAMissingVolumeNull()
    {
        Assert.Null(PopulatedChapter(null).ToDto().Volume);
    }

    [Fact]
    public void ToDto_MapsTheChaptersSourceIds()
    {
        API.Sources.Dtos.SourceId<API.Chapters.Dtos.Chapter> id = Assert.Single(PopulatedChapter(1).ToDto().SourceIds);

        Assert.Equal("MangaDex", id.SeriesSourceName);
        Assert.Equal("chapter-site-id", id.IdOnConnectorSite);
        Assert.True(id.UseForDownload);
    }
}
