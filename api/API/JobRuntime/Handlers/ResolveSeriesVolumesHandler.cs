using API.JobRuntime.Interfaces;
using System.Text.Json;
using API.Schema.JobsContext;
using API.Schema.SeriesContext;
using API.Services;

namespace API.JobRuntime.Handlers;

/// <summary>Payload for <see cref="ResolveSeriesVolumesHandler"/>.</summary>
public record ResolveSeriesVolumesPayload(string SeriesKey);

/// <summary>
/// Resolves one series' chapter→volume assignments via <see cref="VolumeResolutionService"/> (auto-match,
/// exact sources, colour heuristic) — replacing the ResolveMissingVolumesForSeries worker.
/// </summary>
public class ResolveSeriesVolumesHandler(SeriesContext seriesContext, VolumeResolutionService volumeResolutionService) : IJobHandler
{
    public const string Type = "ResolveSeriesVolumes";

    public static string PayloadFor(string seriesKey) =>
        JsonSerializer.Serialize(new ResolveSeriesVolumesPayload(seriesKey));

    public async Task ExecuteAsync(Job job, CancellationToken ct)
    {
        ResolveSeriesVolumesPayload payload = JsonSerializer.Deserialize<ResolveSeriesVolumesPayload>(job.Payload)
            ?? throw new InvalidOperationException($"Invalid {Type} payload: {job.Payload}");
        await volumeResolutionService.ResolveAsync(seriesContext, payload.SeriesKey, ct);
    }
}
