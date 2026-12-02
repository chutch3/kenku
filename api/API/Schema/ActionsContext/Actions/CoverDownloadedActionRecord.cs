using System.ComponentModel.DataAnnotations;
using API.Schema.ActionsContext.Actions.Generic;
using API.Schema.SeriesContext;
using API.Schema.ActionsContext;

namespace API.Schema.ActionsContext.Actions;

public sealed class CoverDownloadedActionRecord(Actions action, DateTime performedAt, string seriesId, string filename)
    : ActionRecord(action, performedAt), IActionWithSeriesRecord
{
    public CoverDownloadedActionRecord(Series manga, string filename) : this(Actions.CoverDownloaded, DateTime.UtcNow, manga.Key, filename) { }

    /// <summary>
    /// Filename on disk
    /// </summary>
    [StringLength(1024)]
    public string Filename { get; init; } = filename;

    public string SeriesId { get; init; } = seriesId;
}