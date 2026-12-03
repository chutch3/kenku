using System.Text.Json;
using API.Schema.ActionsContext;
using API.Schema.JobsContext;
using API.Schema.SeriesContext;
using API.Schema.SeriesContext.MetadataFetchers;
using API.Jobs;
using API.Catalog;

namespace API.Catalog.Metadata;

/// <summary>Payload for <see cref="RefreshExternalMetadataHandler"/>.</summary>
public record RefreshExternalMetadataPayload(string SeriesId);

/// <summary>
/// Refreshes one series' external metadata via <see cref="SeriesService"/> — replacing the bulk
/// UpdateMetadataWorker.
/// </summary>
public class RefreshExternalMetadataHandler(SeriesService seriesService, SeriesContext seriesContext, ActionsContext actionsContext) : IJobHandler
{
    public const string Type = "RefreshExternalMetadata";

    public static string PayloadFor(string seriesId) => JsonSerializer.Serialize(new RefreshExternalMetadataPayload(seriesId));

    public async Task ExecuteAsync(Job job, CancellationToken ct)
    {
        RefreshExternalMetadataPayload payload = JsonSerializer.Deserialize<RefreshExternalMetadataPayload>(job.Payload)
            ?? throw new InvalidOperationException($"Invalid {Type} payload: {job.Payload}");
        await seriesService.RefreshMetadataAsync(
            seriesContext,
            actionsContext,
            payload.SeriesId, ct);
    }
}
