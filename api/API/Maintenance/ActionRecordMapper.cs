using API.Maintenance.Dtos;
using API.Schema.ActionsContext.Actions;
using API.Schema.ActionsContext.Actions.Generic;
using ActionRecordEntity = API.Schema.ActionsContext.ActionRecord;

namespace API.Maintenance;

/// <summary>Flattens the polymorphic action records into one shape; fields a given action does not have stay null.</summary>
public static class ActionRecordMapper
{
    public static ActionRecord ToDto(this ActionRecordEntity a) => new(a.Key)
    {
        Action = a.Action,
        PerformedAt = a.PerformedAt,
        SeriesId = a is IActionWithSeriesRecord series ? series.SeriesId : null,
        ChapterId = a is IActionWithChapterRecord chapter ? chapter.ChapterId : null,
        From = a is DataMovedActionRecord moved ? moved.From : null,
        To = a is DataMovedActionRecord movedTo ? movedTo.To : null,
        Filename = a is CoverDownloadedActionRecord cover ? cover.Filename : null,
        MetadataFetcher = a is MetadataUpdatedActionRecord metadata ? metadata.MetadataFetcher : null,
        ChapterCount = a is ChaptersRetrievedActionRecord retrieved ? retrieved.ChapterCount : null
    };
}
