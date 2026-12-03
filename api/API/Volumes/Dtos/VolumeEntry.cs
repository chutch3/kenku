
using API.Chapters.Dtos;
using API.Volumes;

namespace API.Volumes.Dtos;

/// <summary>One volume with its chapter list and bundling status.</summary>
public record VolumeEntry(
    int VolumeNumber,
    string? Title,
    bool IsBundled,
    string? ArchiveFileName,
    int ChapterCount,
    List<ChapterFileEntry> Chapters,
    int DownloadedChapterCount,
    VolumeBundleState BundleState,
    string BundleReason
);
