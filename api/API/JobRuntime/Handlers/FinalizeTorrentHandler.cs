using API.DownloadClients.Interfaces;
using API.JobRuntime.Interfaces;
using System.Text.Json;
using API.DownloadClients;
using API.Schema.ActionsContext;
using API.Schema.JobsContext;
using API.Schema.SeriesContext;
using API.Services;

namespace API.JobRuntime.Handlers;

/// <summary>Payload for <see cref="FinalizeTorrentHandler"/>: the chapter source and the torrent's save path.</summary>
public record FinalizeTorrentPayload(string SourceIdKey, string SavePath);

/// <summary>
/// Finalises one completed torrent via <see cref="TorrentFinalizationService"/> — replacing the
/// per-completion half of TorrentCompletionWorker. Registered only on the torrent path, where the download
/// client it needs exists.
/// </summary>
public class FinalizeTorrentHandler(TorrentFinalizationService torrentFinalizationService, SeriesContext seriesContext, ActionsContext actionsContext, IDownloadClient downloadClient, KenkuSettings settings) : IJobHandler
{
    public const string Type = "FinalizeTorrent";

    public static string PayloadFor(string sourceIdKey, string savePath) =>
        JsonSerializer.Serialize(new FinalizeTorrentPayload(sourceIdKey, savePath));

    public async Task ExecuteAsync(Job job, CancellationToken ct)
    {
        FinalizeTorrentPayload payload = JsonSerializer.Deserialize<FinalizeTorrentPayload>(job.Payload)
            ?? throw new InvalidOperationException($"Invalid {Type} payload: {job.Payload}");
        await torrentFinalizationService.FinalizeAsync(
            seriesContext,
            actionsContext,
            downloadClient,
            settings,
            payload.SourceIdKey, payload.SavePath, ct);
    }
}
