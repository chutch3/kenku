using System.ComponentModel.DataAnnotations;

namespace API.Library.Volumes.Dtos;

/// <summary>
/// Result of a PUT /Chapter/{id}/volume operation.
/// </summary>
public record ChapterVolumeAssignmentResult(
    [Required] string ChapterId,
    [Required] string ChapterNumber,
    int? VolumeNumber,
    string? MetadataConfidence
);
