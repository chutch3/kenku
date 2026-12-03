using API.Jobs;
using API.Library.Layout;
using API.Library.Layout.Dtos;
using API.Platform;
using API.Schema.ActionsContext;
using API.Schema.ActionsContext.Actions;
using API.Schema.SeriesContext;
using API;
using log4net;
using Microsoft.EntityFrameworkCore;
using JobEntity = API.Schema.JobsContext.Job;

namespace API.Library;

/// <summary>
/// File-level operations on a series' library files: moving a file or folder on disk, and bringing a
/// series' files in line with its layout (preview, reorganize, change layout).
/// </summary>
public class LibraryService(KenkuSettings settings, IJobStore jobStore, IClock clock)
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(LibraryService));

    /// <summary>
    /// Moves a file or folder on disk and records a DataMovedActionRecord. Bails (without touching the DB)
    /// if the source is missing or the destination already exists, so a failed move never records a
    /// phantom action.
    /// </summary>
    public async Task MoveAsync(ActionsContext actionsContext, string fromLocation, string toLocation, CancellationToken ct)
    {
        try
        {
            bool isDir = Directory.Exists(fromLocation);
            bool isFile = File.Exists(fromLocation);
            if (!isDir && !isFile)
            {
                Log.ErrorFormat("Source does not exist at {0}", fromLocation);
                return;
            }

            if (File.Exists(toLocation) || Directory.Exists(toLocation))
            {
                Log.ErrorFormat("Destination already exists at {0}", toLocation);
                return;
            }

            EnsureParentDirectoryExists(toLocation);

            if (isDir)
                Directory.Move(fromLocation, toLocation);
            else
                File.Move(fromLocation, toLocation);
        }
        catch (Exception e)
        {
            Log.Error(e);
            return; // Bail out on IO failure so we don't record a phantom move.
        }

        actionsContext.Actions.Add(new DataMovedActionRecord(fromLocation, toLocation));
        if (await actionsContext.Sync(ct, typeof(LibraryService), nameof(MoveAsync)) is { success: false } syncError)
            Log.ErrorFormat("Failed to save database changes: {0}", syncError.exceptionMessage);
    }

    /// <summary>The file moves needed to bring a series' files in line with its layout, or null if the series does not exist.</summary>
    public async Task<ReorganizePreviewResult?> GetReorganizePreviewAsync(SeriesContext context, string seriesId, CancellationToken ct)
    {
        Series? series = await LoadWithChaptersAsync(context, seriesId, ct);
        return series is null ? null : ComputeReorganizePreview(series);
    }

    /// <summary>
    /// Enqueues a placement job for each file that needs moving. The job id is empty when there is nothing
    /// to move; null means the series does not exist.
    /// </summary>
    public async Task<ReorganizeJobResult?> ReorganizeAsync(SeriesContext context, string seriesId, CancellationToken ct)
    {
        Series? series = await LoadWithChaptersAsync(context, seriesId, ct);
        if (series is null)
            return null;

        ReorganizePreviewResult preview = ComputeReorganizePreview(series);

        if (preview.Moves.Count == 0)
            return new ReorganizeJobResult(string.Empty);

        var chaptersByPath = series.Chapters
            .Where(c => !c.IsBundled && c.FullArchiveFilePath != null)
            .ToDictionary(c => c.FullArchiveFilePath!, c => c);

        var jobs = preview.Moves
            .Where(m => chaptersByPath.ContainsKey(m.From))
            .Select(m =>
            {
                Chapter chapter = chaptersByPath[m.From];
                string newFileName = Path.GetRelativePath(series.FullDirectoryPath, m.To);
                return new JobEntity(PlaceChapterFileHandler.Type,
                    PlaceChapterFileHandler.PayloadFor(chapter.Key, newFileName), clock.UtcNow,
                    resourceKey: series.Key, dedupKey: ChapterFilePlacementReconciler.DedupKey(chapter.Key));
            })
            .ToList();

        if (jobs.Count == 0)
            return new ReorganizeJobResult(string.Empty);

        foreach (JobEntity job in jobs)
            await jobStore.EnqueueAsync(job, ct);

        return new ReorganizeJobResult(jobs[0].Key);
    }

    /// <summary>
    /// Stores the layout preference and returns a reorganize preview using the new layout, or null if the
    /// series does not exist. Does not move any files.
    /// </summary>
    public async Task<LibraryLayoutResult?> ChangeLayoutAsync(SeriesContext context, string seriesId, LibraryLayout layout, CancellationToken ct)
    {
        Series? series = await LoadWithChaptersAsync(context, seriesId, ct);
        if (series is null)
            return null;

        series.LibraryLayout = layout;
        await context.Sync(ct, typeof(LibraryService), nameof(ChangeLayoutAsync));

        return new LibraryLayoutResult(series.LibraryLayout.ToString(), ComputeReorganizePreview(series));
    }

    private static async Task<Series?> LoadWithChaptersAsync(SeriesContext context, string seriesId, CancellationToken ct)
    {
        Series? series = await context.Series
            .Include(m => m.Library)
            .Include(m => m.Chapters)
            .FirstOrDefaultAsync(m => m.Key == seriesId, ct);

        foreach (Chapter chapter in series?.Chapters ?? [])
            chapter.ParentSeries = series!;

        return series;
    }

    private static void EnsureParentDirectoryExists(string path)
    {
        string? parentDir = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(parentDir))
            Directory.CreateDirectory(parentDir);
    }

    private ReorganizePreviewResult ComputeReorganizePreview(Series series)
    {
        var moves = new List<FileMove>();

        foreach (Chapter chapter in series.Chapters)
        {
            if (chapter.IsBundled)
                continue;

            string? currentPath = chapter.FullArchiveFilePath;
            if (currentPath is null)
                continue;

            string targetPath = ComputeTargetPath(series, chapter);

            if (currentPath != targetPath)
                moves.Add(new FileMove(From: currentPath, To: targetPath));
        }

        var creates = moves
            .Select(m => Path.GetDirectoryName(m.To) + Path.DirectorySeparatorChar)
            .Distinct()
            .Where(dir => !string.IsNullOrEmpty(dir) && !Directory.Exists(dir.TrimEnd(Path.DirectorySeparatorChar)))
            .ToList();

        var movedFromDirs = moves
            .Select(m => Path.GetDirectoryName(m.From))
            .Where(d => !string.IsNullOrEmpty(d))
            .Distinct()
            .ToList();

        var movedFromFiles = moves.Select(m => m.From).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var deletes = movedFromDirs
            .Where(dir =>
            {
                if (!Directory.Exists(dir))
                    return false;
                bool remaining = Directory.EnumerateFiles(dir!, "*", SearchOption.AllDirectories)
                    .Any(f => !movedFromFiles.Contains(f));
                return !remaining;
            })
            .Select(dir => dir + Path.DirectorySeparatorChar)
            .ToList();

        return new ReorganizePreviewResult(moves, creates, deletes);
    }

    private string ComputeTargetPath(Series series, Chapter chapter) =>
        LibraryLayoutResolver
            .ComputePath(series.LibraryLayout, series.FullDirectoryPath, chapter.VolumeNumber,
                chapter.GetArchiveFileName(settings.ChapterNamingScheme))
            .FullPath;
}
