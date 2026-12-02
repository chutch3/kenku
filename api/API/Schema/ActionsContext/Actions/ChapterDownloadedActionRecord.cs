using API.Schema.ActionsContext.Actions.Generic;
using API.Schema.SeriesContext;
using API.Schema.ActionsContext;

namespace API.Schema.ActionsContext.Actions;

public sealed class ChapterDownloadedActionRecord(Actions action, DateTime performedAt, string seriesId, string chapterId) : ActionRecord(action, performedAt), IActionWithChapterRecord, IActionWithSeriesRecord
{
    public ChapterDownloadedActionRecord(Series manga, Chapter chapter) : this(Actions.ChapterDownloaded, DateTime.UtcNow, manga.Key, chapter.Key) { }
    public string ChapterId { get; init; } = chapterId;
    public string SeriesId { get; init; } = seriesId;
}