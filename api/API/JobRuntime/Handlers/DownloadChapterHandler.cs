using API.JobRuntime.Interfaces;
using System.Text.Json;
using API.Schema.ActionsContext;
using API.Schema.JobsContext;
using API.Schema.SeriesContext;
using API.Services;

namespace API.JobRuntime.Handlers;

/// <summary>Payload for <see cref="DownloadChapterHandler"/>. <see cref="DownloadChapterPayload.PinnedArchiveUrl"/> carries
/// a user-chosen download from a multi-option post, bypassing URL resolution.</summary>
public record DownloadChapterPayload(string ChapterKey, string? PinnedArchiveUrl = null, bool Force = false);

/// <summary>
/// Downloads one chapter via <see cref="ChapterDownloadService"/> (resolve → acquire .cbz → mark
/// Downloaded → cover → enqueue ready bundles) — replacing the DownloadChapterFromSource worker. A failure
/// throws so the dispatcher records it and applies bounded retry / NeedsAttention (AF2c).
/// </summary>
public class DownloadChapterHandler(ChapterDownloadService chapterDownloadService, SeriesContext seriesContext, ActionsContext actionsContext) : IJobHandler
{
    public const string Type = "DownloadChapter";

    public static string PayloadFor(string chapterKey, string? pinnedArchiveUrl = null, bool force = false) =>
        JsonSerializer.Serialize(new DownloadChapterPayload(chapterKey, pinnedArchiveUrl, force));

    public async Task ExecuteAsync(Job job, CancellationToken ct)
    {
        DownloadChapterPayload payload = JsonSerializer.Deserialize<DownloadChapterPayload>(job.Payload)
            ?? throw new InvalidOperationException($"Invalid {Type} payload: {job.Payload}");

        DownloadOutcome outcome = await chapterDownloadService.DownloadAsync(
            seriesContext,
            actionsContext,
            payload.ChapterKey, ct, payload.PinnedArchiveUrl, payload.Force);
        job.Progress = outcome switch
        {
            DownloadOutcome.Downloaded => "chapter downloaded",
            DownloadOutcome.AlreadyDownloaded => "already on disk — nothing to do",
            DownloadOutcome.Deferred => "handed to the download client; finalised when the torrent completes",
            _ => job.Progress
        };
    }
}
