using AltTitleEntity = API.Schema.SeriesContext.AltTitle;
using AuthorEntity = API.Schema.SeriesContext.Author;
using LinkEntity = API.Schema.SeriesContext.Link;
using SeriesEntity = API.Schema.SeriesContext.Series;
using SourceIdEntity = API.Schema.SeriesContext.SourceId<API.Schema.SeriesContext.Series>;


using API.Sources.Dtos;
using API.Catalog.Dtos;
using API.Chapters;

namespace API.Catalog;

/// <summary>Maps the persisted series aggregate to its wire types. Navigations must be loaded by the caller.</summary>
public static class SeriesMapper
{
    public static Author ToDto(this AuthorEntity a) => new(a.Key, a.AuthorName);

    public static Link ToDto(this LinkEntity l) => new(l.Key, l.LinkProvider, l.LinkUrl);

    public static AltTitle ToDto(this AltTitleEntity a) => new(a.Language, a.Title);

    public static SourceId<Series> ToDto(this SourceIdEntity id) =>
        new(id.Key, id.SeriesSourceName, id.ObjId, id.IdOnConnectorSite, id.WebsiteUrl, id.UseForDownload, id.ScanGroup, id.Language);

    public static MinimalSeries ToMinimalDto(this SeriesEntity m) =>
        new(m.Key, m.Name, m.Description, m.ReleaseStatus, m.SourceIds.Select(id => id.ToDto()),
            m.LibraryId, m.OriginalLanguage, m.CoverUrl, m.CoverFileNameInCache);

    public static Series ToDto(this SeriesEntity m) => m.ToDto(m.SourceIds.Select(id => id.ToDto()));

    /// <summary>For a series that is not saved yet, whose source id comes from the connector rather than the entity.</summary>
    public static Series ToDto(this SeriesEntity m, IEnumerable<SourceId<Series>> sourceIds) =>
        new(m.Key, m.Name, m.Description, m.ReleaseStatus, sourceIds, m.IgnoreChaptersBefore, m.Year, m.OriginalLanguage,
            m.Authors.Select(a => a.ToDto()), m.SeriesTags.Select(t => t.Tag), m.Links.Select(l => l.ToDto()),
            m.AltTitles.Select(a => a.ToDto()), m.LibraryId, m.CoverUrl, m.CoverFileNameInCache);
}
