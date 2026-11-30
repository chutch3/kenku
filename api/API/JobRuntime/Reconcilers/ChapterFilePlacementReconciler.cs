using API.JobRuntime.Interfaces;
using API.JobRuntime.Handlers;
using API.Schema.JobsContext;
using API.Schema.SeriesContext;
using API.Services;
using Microsoft.EntityFrameworkCore;

namespace API.JobRuntime.Reconcilers;

/// <summary>
/// Periodically enqueues a <see cref="PlaceChapterFileHandler"/> job for every downloaded, unbundled
/// chapter whose stored filename has drifted from the current naming scheme / layout. Replaces the
/// SyncChapterFileNames worker — runs often so a chapter whose volume resolves after download is
/// reconciled promptly instead of CheckDownloaded thrashing its Downloaded flag (#23); deduped per chapter.
/// </summary>
public class ChapterFilePlacementReconciler(SeriesContext context, IJobStore store, KenkuSettings settings, IClock clock)
    : IReconciler
{
    public static string DedupKey(string chapterKey) => $"place-chapter:{chapterKey}";

    /// <summary>Enqueues a placement job for each downloaded, unbundled chapter whose filename has drifted, deduped.</summary>
    public async Task<int> ReconcileAsync(CancellationToken ct)
    {
        var chapters = await context.Chapters
            .Include(c => c.ParentSeries)
            .ThenInclude(m => m.Library)
            .Where(c => c.Downloaded && c.FileName != null && !c.IsBundled)
            .ToListAsync(ct);

        var placement = new ChapterFilePlacementService(settings);
        int enqueued = 0;
        foreach (var chapter in chapters)
        {
            if (chapter.FileName == placement.ExpectedFileName(chapter.ParentSeries, chapter)) continue;
            await store.EnqueueAsync(new Job(PlaceChapterFileHandler.Type,
                PlaceChapterFileHandler.PayloadFor(chapter.Key), clock.UtcNow,
                resourceKey: chapter.ParentSeries.Key, dedupKey: DedupKey(chapter.Key)), ct);
            enqueued++;
        }
        return enqueued;
    }
}
