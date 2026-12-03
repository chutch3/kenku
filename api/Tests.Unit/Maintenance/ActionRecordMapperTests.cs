using API.Maintenance;
using ActionRecordDto = API.Maintenance.Dtos.ActionRecord;
using API.Schema.ActionsContext.Actions;
using ActionKind = API.Schema.ActionsContext.Actions.Actions;

namespace API.Tests.Unit.Maintenance;

public class ActionRecordMapperTests
{
    [Fact]
    public void DataMoved_FillsFromAndToOnly()
    {
        ActionRecordDto dto = new DataMovedActionRecord("/old", "/new").ToDto();

        Assert.Equal(ActionKind.DataMoved, dto.Action);
        Assert.Equal("/old", dto.From);
        Assert.Equal("/new", dto.To);
        Assert.Null(dto.SeriesId);
        Assert.Null(dto.ChapterId);
        Assert.Null(dto.Filename);
    }

    [Fact]
    public void ChapterDownloaded_FillsSeriesAndChapterIds()
    {
        var record = new ChapterDownloadedActionRecord(ActionKind.ChapterDownloaded,
            DateTime.UtcNow, "series-key", "chapter-key");

        ActionRecordDto dto = record.ToDto();

        Assert.Equal("series-key", dto.SeriesId);
        Assert.Equal("chapter-key", dto.ChapterId);
        Assert.Null(dto.From);
        Assert.Null(dto.ChapterCount);
    }

    [Fact]
    public void ChaptersRetrieved_FillsTheCount()
    {
        var record = new ChaptersRetrievedActionRecord(ActionKind.ChaptersRetrieved,
            DateTime.UtcNow, "series-key") { ChapterCount = 7 };

        ActionRecordDto dto = record.ToDto();

        Assert.Equal("series-key", dto.SeriesId);
        Assert.Equal(7, dto.ChapterCount);
        Assert.Null(dto.ChapterId);
    }

    [Fact]
    public void CoverDownloaded_FillsTheFilename()
    {
        var record = new CoverDownloadedActionRecord(ActionKind.CoverDownloaded,
            DateTime.UtcNow, "series-key", "cover.jpg");

        ActionRecordDto dto = record.ToDto();

        Assert.Equal("cover.jpg", dto.Filename);
        Assert.Equal("series-key", dto.SeriesId);
    }

    [Fact]
    public void MetadataUpdated_FillsTheFetcherName()
    {
        var record = new MetadataUpdatedActionRecord(ActionKind.MetadataUpdated,
            DateTime.UtcNow, "series-key", "AniList");

        ActionRecordDto dto = record.ToDto();

        Assert.Equal("AniList", dto.MetadataFetcher);
        Assert.Equal("series-key", dto.SeriesId);
    }
}
