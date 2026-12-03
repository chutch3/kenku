using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using API.Platform;
using API.Sources.Dtos;
using API.Catalog.Dtos;

namespace API.Chapters.Dtos;

/// <summary>
/// <see cref="API.Schema.SeriesContext.Chapter"/> DTO
/// </summary>
public sealed record Chapter(string Key, string SeriesId, int? Volume, string ChapterNumber, string? Title, IEnumerable<SourceId<Chapter>> SourceIds, bool Downloaded, string? FileName, int MissingPageCount = 0) : Identifiable(Key)
{
    /// <summary>
    /// Identifier of the Series this Chapter belongs to
    /// </summary>
    [Required]
    [Description("Identifier of the Series this Chapter belongs to")]
    public string SeriesId { get; init; } = SeriesId;
    
    /// <summary>
    /// Volume number
    /// </summary>
    [Required]
    [Description("Volume number")]
    public int? Volume { get; init; } = Volume;
    
    /// <summary>
    /// Chapter number
    /// </summary>
    [Required]
    [Description("Chapter number")]
    public string ChapterNumber { get; init; } = ChapterNumber;
    
    /// <summary>
    /// Title of the Chapter
    /// </summary>
    [Required]
    [Description("Title of the Chapter")]
    public string? Title { get; init; } = Title;
    
    /// <summary>
    /// Whether Chapter is Downloaded (on disk)
    /// </summary>
    [Required]
    [Description("Whether Chapter is Downloaded (on disk)")]
    public bool Downloaded { get; init; } = Downloaded;
    
    /// <summary>
    /// Ids of the Series on SeriesSources
    /// </summary>
    [Required]
    [Description("Ids of the Series on SeriesSources")]
    public IEnumerable<SourceId<Chapter>> SourceIds { get; init; } = SourceIds;
    
    /// <summary>
    /// Filename of the archive
    /// </summary>
    [Description("Filename of the archive")]
    public string? FileName { get; init; } = FileName;

    /// <summary>
    /// How many pages the source couldn't deliver (0 = complete; &gt;0 = saved but incomplete)
    /// </summary>
    [Required]
    [Description("How many pages the source couldn't deliver (0 = complete; >0 = saved but incomplete)")]
    public int MissingPageCount { get; init; } = MissingPageCount;
}