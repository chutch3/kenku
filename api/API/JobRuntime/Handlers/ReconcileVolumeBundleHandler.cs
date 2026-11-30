using API.JobRuntime.Interfaces;
using System.Text.Json;
using API.Schema.JobsContext;
using API.Schema.SeriesContext;
using API.Services;

namespace API.JobRuntime.Handlers;

/// <summary>What a <see cref="ReconcileVolumeBundleHandler"/> job should do to the volume.</summary>
public enum BundleAction
{
    /// <summary>Make the bundle correct: bundle if ready, rebuild if stale, no-op if fresh (reconciler/auto).</summary>
    Reconcile,
    /// <summary>Force-bundle the volume's loose chapters now (manual bundle).</summary>
    Bundle,
    /// <summary>Split the bundle back into chapter files (manual unbundle).</summary>
    Unbundle
}

/// <summary>Payload for <see cref="ReconcileVolumeBundleHandler"/>.</summary>
public record ReconcileVolumeBundlePayload(string SeriesKey, int Volume, BundleAction Action = BundleAction.Reconcile);

/// <summary>
/// The single home for VolumeCBZ bundling: reconcile (bundle / rebuild / no-op), force-bundle, or unbundle
/// one volume via <see cref="VolumeBundler"/> — replacing the BundleVolume / UnbundleVolume /
/// EnsureReadyVolumesBundled / EnsureBundledVolumesFresh workers.
/// </summary>
public class ReconcileVolumeBundleHandler(SeriesContext seriesContext, VolumeBundler volumeBundler) : IJobHandler
{
    public const string Type = "ReconcileVolumeBundle";

    public static string PayloadFor(string seriesKey, int volume, BundleAction action = BundleAction.Reconcile) =>
        JsonSerializer.Serialize(new ReconcileVolumeBundlePayload(seriesKey, volume, action));

    public async Task ExecuteAsync(Job job, CancellationToken ct)
    {
        ReconcileVolumeBundlePayload payload = JsonSerializer.Deserialize<ReconcileVolumeBundlePayload>(job.Payload)
            ?? throw new InvalidOperationException($"Invalid {Type} payload: {job.Payload}");

        Task work = payload.Action switch
        {
            BundleAction.Bundle => volumeBundler.BundleAsync(seriesContext, payload.SeriesKey, payload.Volume, ct),
            BundleAction.Unbundle => volumeBundler.UnbundleAsync(seriesContext, payload.SeriesKey, payload.Volume, ct),
            _ => volumeBundler.ReconcileAsync(seriesContext, payload.SeriesKey, payload.Volume, ct)
        };
        await work;
    }
}
