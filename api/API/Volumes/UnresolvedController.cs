using API.Schema.SeriesContext;
using API.Volumes.Dtos;
using Asp.Versioning;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using static Microsoft.AspNetCore.Http.StatusCodes;

// ReSharper disable InconsistentNaming

namespace API.Volumes;

[ApiVersion(2)]
[ApiController]
[Route("v{v:apiVersion}/Library")]
public class UnresolvedController(SeriesContext context, VolumeService volumes) : ControllerBase
{
    /// <summary>
    /// Returns a dashboard of manga with unresolved chapters or missing files.
    /// Unresolved: Downloaded == true &amp;&amp; VolumeNumber == null.
    /// Missing: Downloaded == true &amp;&amp; FileName == null.
    /// Only manga with FileLibraryId != null are included.
    /// </summary>
    /// <response code="200">Dashboard result; manga list may be empty</response>
    [HttpGet("unresolved")]
    [ProducesResponseType<UnresolvedDashboardResult>(Status200OK, "application/json")]
    public async Task<Ok<UnresolvedDashboardResult>> GetUnresolved()
    {
        return TypedResults.Ok(await volumes.GetUnresolvedAsync(context, HttpContext.RequestAborted));
    }
}
