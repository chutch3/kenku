using API.DownloadClients.Interfaces;
using API.JobRuntime.Interfaces;
using System.Text.Json;
using API.Schema.ActionsContext;
using API.Schema.JobsContext;
using API.Schema.SeriesContext;
using API.Services;

namespace API.JobRuntime.Handlers;

/// <summary>Payload for <see cref="FinalizePackHandler"/>: the pack's client tag, its series, and the save path.</summary>
public record FinalizePackPayload(string Tag, string SeriesKey, string SavePath);

/// <summary>
/// Finalises one completed pack torrent (tag <c>pack:{seriesKey}:{hash}</c>) by fanning its archives
/// out to every chapter of the series they cover — the pack counterpart of
/// <see cref="FinalizeTorrentHandler"/>.
/// </summary>
public class FinalizePackHandler(TorrentFinalizationService torrentFinalizationService, SeriesContext seriesContext, ActionsContext actionsContext, IDownloadClient downloadClient, KenkuSettings settings) : IJobHandler
{
    public const string Type = "FinalizePack";

    public static string PayloadFor(string tag, string seriesKey, string savePath) =>
        JsonSerializer.Serialize(new FinalizePackPayload(tag, seriesKey, savePath));

    public async Task ExecuteAsync(Job job, CancellationToken ct)
    {
        FinalizePackPayload payload = JsonSerializer.Deserialize<FinalizePackPayload>(job.Payload)
            ?? throw new InvalidOperationException($"Invalid {Type} payload: {job.Payload}");
        await torrentFinalizationService.FinalizePackAsync(
            seriesContext,
            actionsContext,
            downloadClient,
            settings,
            payload.Tag, payload.SeriesKey, payload.SavePath, ct);
    }
}
