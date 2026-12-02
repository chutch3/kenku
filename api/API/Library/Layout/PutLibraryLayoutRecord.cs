using API.Schema.SeriesContext;

namespace API.Library.Layout;

/// <summary>Request body for PUT /api/v2/Series/{seriesId}/libraryLayout.</summary>
public record PutLibraryLayoutRecord(LibraryLayout Layout);
