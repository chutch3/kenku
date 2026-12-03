using System.Text.Json;
using API.Schema.JobsContext;
using API.Schema.SeriesContext;
using API.Jobs;

namespace API.Volumes;

/// <summary>Payload for <see cref="ResolveSeriesVolumesHandler"/>.</summary>
public record ResolveSeriesVolumesPayload(string SeriesKey);

/// <summary>
/// Resolves one series' chapter→volume assignments via <see cref="VolumeService"/> (auto-match,
/// exact sources, colour heuristic) — replacing the ResolveMissingVolumesForSeries worker.
/// </summary>
public class ResolveSeriesVolumesHandler(SeriesContext seriesContext, VolumeService volumes) : IJobHandler
{
    public const string Type = "ResolveSeriesVolumes";

    public static string PayloadFor(string seriesKey) =>
        JsonSerializer.Serialize(new ResolveSeriesVolumesPayload(seriesKey));

    public async Task ExecuteAsync(Job job, CancellationToken ct)
    {
        ResolveSeriesVolumesPayload payload = JsonSerializer.Deserialize<ResolveSeriesVolumesPayload>(job.Payload)
            ?? throw new InvalidOperationException($"Invalid {Type} payload: {job.Payload}");
        await volumes.ResolveAsync(seriesContext, payload.SeriesKey, ct);
    }
}
