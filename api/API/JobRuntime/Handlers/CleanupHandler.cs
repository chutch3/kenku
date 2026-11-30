using API.JobRuntime.Interfaces;
using System.Text.Json;
using API.Connectors;
using API.Schema.JobsContext;
using API.Schema.NotificationsContext;
using API.Schema.SeriesContext;
using API.Services;

namespace API.JobRuntime.Handlers;

/// <summary>Payload for <see cref="CleanupHandler"/>. DryRun/Force apply only to <see cref="CleanupKind.OrphanedFiles"/>.</summary>
public record CleanupPayload(CleanupKind Kind, bool DryRun = false, bool Force = false);

/// <summary>
/// Parameterized cleanup job: runs one <see cref="CleanupKind"/> via <see cref="CleanupService"/> — replacing
/// the RemoveOldNotifications / CleanupSeriesCovers / CleanupSourceIdsWithoutSource workers.
/// </summary>
public class CleanupHandler(CleanupService cleanupService, NotificationsContext notificationsContext, SeriesContext seriesContext, KenkuSettings settings, IEnumerable<SeriesSource> connectors, JobsContext jobsContext, Interfaces.IClock clock) : IJobHandler
{
    public const string Type = "Cleanup";

    public static string PayloadFor(CleanupKind kind, bool dryRun = false, bool force = false) =>
        JsonSerializer.Serialize(new CleanupPayload(kind, dryRun, force));

    public async Task ExecuteAsync(Job job, CancellationToken ct)
    {
        CleanupPayload payload = JsonSerializer.Deserialize<CleanupPayload>(job.Payload)
            ?? throw new InvalidOperationException($"Invalid {Type} payload: {job.Payload}");

        switch (payload.Kind)
        {
            case CleanupKind.OldNotifications:
                await cleanupService.RemoveOldNotificationsAsync(notificationsContext, ct);
                break;
            case CleanupKind.SeriesCovers:
                cleanupService.CleanupSeriesCovers(seriesContext, settings, ct);
                break;
            case CleanupKind.OrphanSourceIds:
                await cleanupService.CleanupOrphanSourceIdsAsync(seriesContext,
                    connectors, settings, ct);
                break;
            case CleanupKind.OrphanedFiles:
                await cleanupService.CleanupOrphanedFilesAsync(seriesContext,
                    payload.DryRun, payload.Force, ct);
                break;
            case CleanupKind.CompletedJobs:
                await cleanupService.CleanupCompletedJobsAsync(jobsContext,
                    clock.UtcNow,
                    TimeSpan.FromDays(settings.CompletedJobRetentionDays), ct);
                break;
        }
    }
}
