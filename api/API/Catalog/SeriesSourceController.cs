using SeriesSourceImpl = API.Catalog.Sources.SeriesSource;
using API.Schema.SeriesContext;
using API;
using API.Catalog.Dtos;
using API.Catalog.Sources;
using Asp.Versioning;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using static Microsoft.AspNetCore.Http.StatusCodes;
// ReSharper disable InconsistentNaming

namespace API.Catalog;

[ApiVersion(2)]
[ApiController]
[Route("v{v:apiVersion}/[controller]")]
public class SeriesSourceController(SeriesContext context, IEnumerable<SeriesSourceImpl> connectors, KenkuSettings settings) : ControllerBase
{
    /// <summary>
    /// Get all <see cref="API.Catalog.Sources.SeriesSource"/> (Scanlation-Sites)
    /// </summary>
    /// <response code="200">Names of <see cref="API.Catalog.Sources.SeriesSource"/> (Scanlation-Sites)</response>
    [HttpGet]
    [ProducesResponseType<List<Dtos.SeriesSource>>(Status200OK, "application/json")]
    public Ok<List<Dtos.SeriesSource>> GetConnectors()
    {
        return TypedResults.Ok(connectors
            .Select(ToDto)
            .ToList());
    }

    /// <summary>
    /// Returns the <see cref="API.Catalog.Sources.SeriesSource"/> (Scanlation-Sites) with the requested Name
    /// </summary>
    /// <param name="SeriesSourceName"><see cref="API.Catalog.Sources.SeriesSource"/>.Name</param>
    /// <response code="200"></response>
    /// <response code="404"><see cref="Dtos.SeriesSource"/> (Scanlation-Sites) with Name not found.</response>
    [HttpGet("{SeriesSourceName}")]
    [ProducesResponseType<Dtos.SeriesSource>(Status200OK, "application/json")]
    [ProducesResponseType<string>(Status404NotFound, "text/plain")]
    public Results<Ok<Dtos.SeriesSource>, NotFound<string>> GetConnector(string SeriesSourceName)
    {
        if (connectors.FirstOrDefault(c => c.Name.Equals(SeriesSourceName, StringComparison.InvariantCultureIgnoreCase)) is not { } connector)
            return TypedResults.NotFound(nameof(SeriesSourceName));
        
        return TypedResults.Ok(ToDto(connector));
    }
    
    /// <summary>
    /// Get all <see cref="API.Catalog.Sources.SeriesSource"/> (Scanlation-Sites) with <paramref name="Enabled"/>-Status
    /// </summary>
    /// <response code="200"></response>
    [HttpGet("Enabled/{Enabled}")]
    [ProducesResponseType<List<Dtos.SeriesSource>>(Status200OK, "application/json")]
    public Ok<List<Dtos.SeriesSource>> GetEnabledConnectors(bool Enabled)
    {
        return TypedResults.Ok(connectors
            .Where(c => c.Enabled == Enabled)
            .Select(ToDto)
            .ToList());
    }

    /// <summary>
    /// Enabled or disables <see cref="API.Catalog.Sources.SeriesSource"/> (Scanlation-Sites) with Name
    /// </summary>
    /// <param name="SeriesSourceName"><see cref="API.Catalog.Sources.SeriesSource"/>.Name</param>
    /// <param name="Enabled">Set true to enable, false to disable</param>
    /// <response code="200"></response>
    /// <response code="404"><see cref="API.Catalog.Sources.SeriesSource"/> (Scanlation-Sites) with Name not found.</response>
    /// <response code="500">Error during Database Operation</response>
    [HttpPatch("{SeriesSourceName}/SetEnabled/{Enabled}")]
    [ProducesResponseType(Status200OK)]
    [ProducesResponseType<string>(Status404NotFound, "text/plain")]
    public Results<Ok, NotFound<string>> SetEnabled(string SeriesSourceName, bool Enabled)
    {
        if (connectors.FirstOrDefault(c => c.Name.Equals(SeriesSourceName, StringComparison.InvariantCultureIgnoreCase)) is not { } connector)
            return TypedResults.NotFound(nameof(SeriesSourceName));
        
        connector.Enabled = Enabled;
        settings.SetConnectorEnabled(connector.Name, Enabled);
        
        return TypedResults.Ok();
    }

    private static Dtos.SeriesSource ToDto(SeriesSourceImpl c) =>
        new(c.Name, c.Enabled, c.IconUrl, c.SupportedLanguages, c.Kind, c.ContentType);
}
