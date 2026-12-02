namespace API.Library.Layout.Dtos;

/// <summary>Response body for PUT /api/v2/Series/{seriesId}/libraryLayout.</summary>
public record LibraryLayoutResult(string Layout, ReorganizePreviewResult ReorganizePreview);
