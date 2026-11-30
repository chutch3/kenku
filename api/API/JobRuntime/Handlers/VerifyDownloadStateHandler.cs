using API.JobRuntime.Interfaces;
using API.Schema.JobsContext;
using API.Schema.SeriesContext;
using API.Services;

namespace API.JobRuntime.Handlers;

/// <summary>
/// Re-checks every chapter's Downloaded flag against disk via <see cref="DownloadStateService"/> —
/// replacing the UpdateChaptersDownloaded worker. A single payload-less bulk job.
/// </summary>
public class VerifyDownloadStateHandler(DownloadStateService downloadStateService, SeriesContext seriesContext, KenkuSettings settings) : IJobHandler
{
    public const string Type = "VerifyDownloadState";

    public static string Payload() => "{}";

    public async Task ExecuteAsync(Job job, CancellationToken ct)
    {
        await downloadStateService.VerifyAllAsync(
            seriesContext, settings, ct);
    }
}
