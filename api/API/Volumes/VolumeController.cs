using API.Schema.SeriesContext;
using API.Volumes.Dtos;
using Asp.Versioning;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using static Microsoft.AspNetCore.Http.StatusCodes;
using SchemaSeries = API.Schema.SeriesContext.Series;

// ReSharper disable InconsistentNaming

namespace API.Volumes;

[ApiVersion(2)]
[ApiController]
[Route("v{v:apiVersion}/Series/{SeriesId}")]
public class VolumeController(SeriesContext context, VolumeService volumes)
    : ControllerBase
{
    /// <summary>
    /// Returns volumes and chapters for a manga, grouped by volume number.
    /// </summary>
    /// <param name="SeriesId"><see cref="Series"/>.Key</param>
    /// <response code="200">Volume listing with chapter file status</response>
    /// <response code="404">Series not found</response>
    [HttpGet("volumes")]
    [ProducesResponseType<VolumeListResult>(Status200OK, "application/json")]
    [ProducesResponseType<string>(Status404NotFound, "text/plain")]
    public async Task<Results<Ok<VolumeListResult>, NotFound<string>>> GetVolumes(string SeriesId)
    {
        if (await volumes.GetVolumesAsync(context, SeriesId, HttpContext.RequestAborted) is not { } result)
            return TypedResults.NotFound(nameof(SeriesId));
        return TypedResults.Ok(result);
    }

    /// <summary>
    /// Bulk-assigns chapter numbers to volume numbers for a manga.
    /// Chapters not found are listed in the response; the request is not failed.
    /// Also marks MetadataSource as Manual/Confirmed on the manga.
    /// </summary>
    /// <param name="SeriesId"><see cref="SchemaSeries"/>.Key</param>
    /// <param name="request">Map of ChapterNumber to VolumeNumber</param>
    /// <response code="200">Assignment applied; returns count of applied and list of not-found chapter numbers</response>
    /// <response code="404">Series not found</response>
    [HttpPost("volumes/assignments")]
    [ProducesResponseType<BulkAssignmentResult>(Status200OK, "application/json")]
    [ProducesResponseType<string>(Status404NotFound, "text/plain")]
    public async Task<Results<Ok<BulkAssignmentResult>, NotFound<string>>> PostBulkAssignment(
        string SeriesId, [FromBody] BulkAssignmentRecord request)
    {
        if (await volumes.AssignVolumesAsync(context, SeriesId, request.Assignments, HttpContext.RequestAborted) is not { } result)
            return TypedResults.NotFound(nameof(SeriesId));
        return TypedResults.Ok(result);
    }

    /// <summary>
    /// Enqueues a ReconcileVolumeBundle job to merge all unbundled chapters into a single CBZ.
    /// </summary>
    /// <param name="SeriesId"><see cref="SchemaSeries"/>.Key</param>
    /// <param name="VolumeNumber">Volume number to bundle</param>
    /// <response code="202">Worker queued; returns job ID</response>
    /// <response code="404">Series or VolumeMetadata not found</response>
    /// <response code="409">No unbundled chapters with files to bundle</response>
    [HttpPost("volumes/{VolumeNumber}/bundle")]
    [ProducesResponseType<BundleJobResult>(Status202Accepted, "application/json")]
    [ProducesResponseType<string>(Status404NotFound, "text/plain")]
    [ProducesResponseType<string>(Status409Conflict, "text/plain")]
    public async Task<Results<Accepted<BundleJobResult>, NotFound<string>, Conflict<string>>> PostBundle(string SeriesId, int VolumeNumber)
    {
        VolumeJobOutcome outcome = await volumes.RequestBundleAsync(context, SeriesId, VolumeNumber, HttpContext.RequestAborted);
        return outcome.Status switch
        {
            VolumeJobStatus.Accepted => TypedResults.Accepted<BundleJobResult>((string?)null, new BundleJobResult(outcome.JobKey!)),
            VolumeJobStatus.Conflict => TypedResults.Conflict(outcome.Message!),
            _ => TypedResults.NotFound(nameof(SeriesId))
        };
    }

    /// <summary>
    /// Enqueues a ReconcileVolumeBundle (Unbundle) job to split the bundle CBZ back into chapter CBZs.
    /// </summary>
    /// <param name="SeriesId"><see cref="SchemaSeries"/>.Key</param>
    /// <param name="VolumeNumber">Volume number to unbundle</param>
    /// <response code="202">Worker queued; returns job ID (may include warning if no map exists)</response>
    /// <response code="404">Series or VolumeMetadata not found</response>
    /// <response code="409">Volume is not bundled</response>
    [HttpDelete("volumes/{VolumeNumber}/bundle")]
    [ProducesResponseType<UnbundleJobResult>(Status202Accepted, "application/json")]
    [ProducesResponseType<string>(Status404NotFound, "text/plain")]
    [ProducesResponseType<string>(Status409Conflict, "text/plain")]
    public async Task<Results<Accepted<UnbundleJobResult>, NotFound<string>, Conflict<string>>> DeleteBundle(string SeriesId, int VolumeNumber)
    {
        VolumeJobOutcome outcome = await volumes.RequestUnbundleAsync(context, SeriesId, VolumeNumber, HttpContext.RequestAborted);
        return outcome.Status switch
        {
            VolumeJobStatus.Accepted => TypedResults.Accepted<UnbundleJobResult>((string?)null, new UnbundleJobResult(outcome.JobKey!, outcome.Message)),
            VolumeJobStatus.Conflict => TypedResults.Conflict(outcome.Message!),
            VolumeJobStatus.VolumeNotFound => TypedResults.NotFound(nameof(VolumeNumber)),
            _ => TypedResults.NotFound(nameof(SeriesId))
        };
    }

    // ─── Private helpers ──────────────────────────────────────────────────────
}
