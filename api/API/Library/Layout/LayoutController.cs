using API.Library.Layout.Dtos;
using API.Schema.SeriesContext;
using API.Library;
using Asp.Versioning;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using static Microsoft.AspNetCore.Http.StatusCodes;

namespace API.Library.Layout;

[ApiVersion(2)]
[ApiController]
[Route("v{v:apiVersion}/Series/{SeriesId}")]
public class LayoutController(SeriesContext context, LibraryService library) : ControllerBase
{
    /// <summary>
    /// Returns a dry-run preview of all file moves needed to bring files in line with current metadata.
    /// </summary>
    /// <param name="SeriesId"><see cref="API.Catalog.Dtos.Series"/>.Key</param>
    /// <response code="200">Preview with moves, directories to create, and empty directories to delete</response>
    /// <response code="404">Series not found</response>
    [HttpGet("reorganize/preview")]
    [ProducesResponseType<ReorganizePreviewResult>(Status200OK, "application/json")]
    [ProducesResponseType<string>(Status404NotFound, "text/plain")]
    public async Task<Results<Ok<ReorganizePreviewResult>, NotFound<string>>> GetReorganizePreview(string SeriesId)
    {
        if (await library.GetReorganizePreviewAsync(context, SeriesId, HttpContext.RequestAborted) is not { } preview)
            return TypedResults.NotFound(nameof(SeriesId));
        return TypedResults.Ok(preview);
    }

    /// <summary>
    /// Enqueues a PlaceChapterFile job for each file that needs moving.
    /// </summary>
    /// <param name="SeriesId"><see cref="API.Catalog.Dtos.Series"/>.Key</param>
    /// <response code="202">Jobs enqueued; returns first job key as jobId</response>
    /// <response code="200">Nothing to reorganize</response>
    /// <response code="404">Series not found</response>
    [HttpPost("reorganize")]
    [ProducesResponseType<ReorganizeJobResult>(Status202Accepted, "application/json")]
    [ProducesResponseType<ReorganizeJobResult>(Status200OK, "application/json")]
    [ProducesResponseType<string>(Status404NotFound, "text/plain")]
    public async Task<Results<Accepted<ReorganizeJobResult>, Ok<ReorganizeJobResult>, NotFound<string>>> PostReorganize(string SeriesId)
    {
        if (await library.ReorganizeAsync(context, SeriesId, HttpContext.RequestAborted) is not { } result)
            return TypedResults.NotFound(nameof(SeriesId));
        if (result.JobId.Length == 0)
            return TypedResults.Ok(result);
        return TypedResults.Accepted<ReorganizeJobResult>((string?)null, result);
    }

    /// <summary>
    /// Stores the layout preference and returns a reorganize preview using the new layout.
    /// Does NOT execute any file moves.
    /// </summary>
    /// <param name="SeriesId"><see cref="Schema.SeriesContext.Series"/>.Key</param>
    /// <param name="request">New layout preference</param>
    /// <response code="200">Layout stored; response includes reorganize preview with new layout paths</response>
    /// <response code="404">Series not found</response>
    [HttpPut("libraryLayout")]
    [ProducesResponseType<LibraryLayoutResult>(Status200OK, "application/json")]
    [ProducesResponseType<string>(Status404NotFound, "text/plain")]
    public async Task<Results<Ok<LibraryLayoutResult>, NotFound<string>>> PutLibraryLayout(string SeriesId, [FromBody] PutLibraryLayoutRecord request)
    {
        if (await library.ChangeLayoutAsync(context, SeriesId, request.Layout, HttpContext.RequestAborted) is not { } result)
            return TypedResults.NotFound(nameof(SeriesId));
        return TypedResults.Ok(result);
    }
}
