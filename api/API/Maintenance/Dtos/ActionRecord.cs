using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using API.Schema.ActionsContext.Actions;
using API.Schema.ActionsContext.Actions.Generic;
using API.Catalog.Dtos;
// ReSharper disable UnusedAutoPropertyAccessor.Global

namespace API.Maintenance.Dtos;

public sealed record ActionRecord : Identifiable
{
    public ActionRecord(Schema.ActionsContext.ActionRecord actionRecord) : base(actionRecord.Key)
    {
        Action = actionRecord.Action;
        PerformedAt = actionRecord.PerformedAt;
        SeriesId = actionRecord is IActionWithSeriesRecord manga ? manga.SeriesId : null;
        ChapterId = actionRecord is IActionWithChapterRecord chapter ? chapter.ChapterId : null;
        From = actionRecord is DataMovedActionRecord from ? from.From : null;
        To = actionRecord is DataMovedActionRecord to ? to.To : null;
        Filename = actionRecord is CoverDownloadedActionRecord filename ? filename.Filename : null;
        MetadataFetcher = actionRecord is MetadataUpdatedActionRecord metadata ? metadata.MetadataFetcher : null;
        ChapterCount = actionRecord is ChaptersRetrievedActionRecord retrieved ? retrieved.ChapterCount : null;
    }
    
    /// <summary>
    /// <inheritdoc cref="Schema.ActionsContext.ActionRecord.Action" />
    /// </summary>
    [Required]
    public Actions Action { get; init; }
    
    /// <summary>
    /// <inheritdoc cref="Schema.ActionsContext.ActionRecord.PerformedAt" />
    /// </summary>
    [Required]
    public DateTime PerformedAt { get; init; }
    
    /// <summary>
    /// SeriesId if Record is <see cref="IActionWithSeriesRecord"/>
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SeriesId { get; init; }
    
    /// <summary>
    /// ChapterId if Record is <see cref="IActionWithSeriesRecord"/>
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ChapterId { get; init; }
    
    /// <summary>
    /// FromPath if Record is <see cref="Schema.ActionsContext.Actions.DataMovedActionRecord"/>
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? From { get; init; }
    
    /// <summary>
    /// ToPath if Record is <see cref="Schema.ActionsContext.Actions.DataMovedActionRecord"/>
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? To { get; init; }
    
    /// <summary>
    /// Filename if Record is <see cref="Schema.ActionsContext.Actions.CoverDownloadedActionRecord"/>
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Filename { get; init; }
    
    /// <summary>
    /// <see cref="Schema.SeriesContext.MetadataFetchers.MetadataFetcher"/> if Record is <see cref="Schema.ActionsContext.Actions.MetadataUpdatedActionRecord"/>
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? MetadataFetcher { get; init; }

    /// <summary>
    /// Chapters the connector reported if Record is <see cref="Schema.ActionsContext.Actions.ChaptersRetrievedActionRecord"/>
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ChapterCount { get; init; }
}