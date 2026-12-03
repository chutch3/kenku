using ChapterEntity = API.Schema.SeriesContext.Chapter;
using SourceIdEntity = API.Schema.SeriesContext.SourceId<API.Schema.SeriesContext.Chapter>;


using API.Sources.Dtos;
using API.Catalog;
using API.Chapters.Dtos;

namespace API.Chapters;

/// <summary>Maps a persisted chapter to its wire type. SourceIds must be loaded.</summary>
public static class ChapterMapper
{
    public static SourceId<Chapter> ToDto(this SourceIdEntity id) =>
        new(id.Key, id.SeriesSourceName, id.ObjId, id.IdOnConnectorSite, id.WebsiteUrl, id.UseForDownload, id.ScanGroup, id.Language);

    public static Chapter ToDto(this ChapterEntity c) =>
        new(c.Key, c.ParentSeriesId, c.VolumeNumber, c.ChapterNumber, c.Title,
            c.SourceIds.Select(id => id.ToDto()), c.Downloaded, c.FileName, c.MissingPageCount);
}
