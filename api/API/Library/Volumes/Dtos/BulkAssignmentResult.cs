using System.ComponentModel.DataAnnotations;

namespace API.Library.Volumes.Dtos;

/// <summary>
/// Result of POST /Series/{SeriesId}/volumes/assignments
/// </summary>
public record BulkAssignmentResult(
    [Required] int Applied,
    [Required] List<string> NotFound
);
