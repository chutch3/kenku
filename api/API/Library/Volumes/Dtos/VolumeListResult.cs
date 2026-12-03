using API.Schema.SeriesContext;
using API.Chapters.Dtos;

namespace API.Library.Volumes.Dtos;

/// <summary>Top-level response for GET /api/v2/Series/{seriesId}/volumes.</summary>
public record VolumeListResult(
    int FilesNeedReorganizing,
    LibraryLayout Layout,
    List<VolumeEntry> Volumes,
    List<ChapterFileEntry> Unassigned
);
