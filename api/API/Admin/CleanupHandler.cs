using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using API.Schema.JobsContext;
using API.Schema.NotificationsContext;
using API.Schema.SeriesContext;
using API;
using API.Platform;
using API.Jobs;
using API.Catalog.Covers;
using API.Catalog;
using API.Library;
using API.Sources;

namespace API.Admin;

/// <summary>What a Cleanup job targets.</summary>
public enum CleanupKind
{
    /// <summary>Delete already-sent notifications.</summary>
    OldNotifications,
    /// <summary>Delete cover-cache files no series references.</summary>
    SeriesCovers,
    /// <summary>Delete source-ids whose connector no longer exists (orphans).</summary>
    OrphanSourceIds,
    /// <summary>Delete library archive files not tracked as downloaded chapters or volume bundles.</summary>
    OrphanedFiles,
    /// <summary>Delete completed (Succeeded/Cancelled) jobs older than the retention window.</summary>
    CompletedJobs
}

/// <summary>Payload for <see cref="CleanupHandler"/>. DryRun/Force apply only to <see cref="CleanupKind.OrphanedFiles"/>.</summary>
public record CleanupPayload(CleanupKind Kind, bool DryRun = false, bool Force = false);

/// <summary>
/// Parameterized cleanup job: runs one <see cref="CleanupKind"/> by calling the domain that owns the data —
/// the library, the cover cache, the series service and the job store — and deletes sent notifications itself.
/// </summary>
public class CleanupHandler(LibraryService libraryService, SeriesService seriesService, NotificationsContext notificationsContext, SeriesContext seriesContext, KenkuSettings settings, IJobStore jobStore, IClock clock) : IJobHandler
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
                await notificationsContext.Notifications.Where(n => n.IsSent).ExecuteDeleteAsync(ct);
                break;
            case CleanupKind.SeriesCovers:
                CoverImageCache.RemoveUnreferenced(seriesContext, settings);
                break;
            case CleanupKind.OrphanSourceIds:
                await seriesService.RemoveOrphanSourceIdsAsync(seriesContext, settings, ct);
                break;
            case CleanupKind.OrphanedFiles:
                await libraryService.RemoveOrphanedFilesAsync(seriesContext,
                    payload.DryRun, payload.Force, ct);
                break;
            case CleanupKind.CompletedJobs:
                await jobStore.PruneFinishedAsync(clock.UtcNow - TimeSpan.FromDays(settings.CompletedJobRetentionDays), ct);
                break;
        }
    }
}
