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
/// File-level operations on a series' library files: moving a file or folder on disk, bringing a series'
/// files in line with its layout (preview, reorganize, change layout), and removing archives nothing tracks.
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

    /// <summary>Refuse to auto-delete more than this fraction of a library's archives without <c>force</c>.</summary>
    private const double MaxDeleteFraction = 0.5;

    private static readonly HashSet<string> ArchiveExtensions =
        new(StringComparer.OrdinalIgnoreCase) { ".cbz", ".zip", ".rar" };

    /// <summary>
    /// Deletes archive files in each library that aren't tracked as downloaded chapters or volume bundles. Destructive, so:
    /// <c>dryRun</c> only reports; and without <c>force</c> a library is skipped if none of its archives are
    /// tracked (misconfigured path) or if a majority look orphaned (partial DB) — guarding against wipes.
    /// </summary>
    public async Task RemoveOrphanedFilesAsync(SeriesContext context, bool dryRun, bool force, CancellationToken ct)
    {
        Log.Info($"Starting Orphaned Files Cleanup (DryRun: {dryRun}, Force: {force})...");

        List<FileLibrary> libraries = await context.FileLibraries.ToListAsync(ct);
        List<Chapter> chapters = await context.Chapters
            .Include(c => c.ParentSeries)
            .ThenInclude(m => m.Library)
            .Where(c => c.Downloaded && c.FileName != null)
            .ToListAsync(ct);

        HashSet<string> trackedPaths = new(StringComparer.OrdinalIgnoreCase);
        foreach (Chapter chapter in chapters)
            if (chapter.GetFullFilepath(null) is { } path)
                trackedPaths.Add(Path.GetFullPath(path));
        List<VolumeMetadata> bundles = await context.VolumeMetadata
            .Include(v => v.Series)
            .ThenInclude(m => m.Library)
            .Where(v => v.ArchiveFileName != null)
            .ToListAsync(ct);
        foreach (VolumeMetadata bundle in bundles)
            if (bundle.Series.Library is not null)
                trackedPaths.Add(Path.GetFullPath(Path.Join(bundle.Series.FullDirectoryPath, bundle.ArchiveFileName)));
        Log.Debug($"Found {trackedPaths.Count} tracked files in database.");

        int deletedCount = 0;
        long deletedSize = 0;

        foreach (FileLibrary library in libraries)
        {
            if (!Directory.Exists(library.BasePath))
            {
                Log.Warn($"Library path does not exist: {library.BasePath}");
                continue;
            }

            Log.Debug($"Scanning library: {library.LibraryName} ({library.BasePath})");
            List<string> archives = Directory.GetFiles(library.BasePath, "*", SearchOption.AllDirectories)
                .Select(Path.GetFullPath)
                .Where(p => ArchiveExtensions.Contains(Path.GetExtension(p)))
                .ToList();
            if (archives.Count == 0)
                continue;

            List<string> orphans = archives.Where(p => !trackedPaths.Contains(p)).ToList();
            int trackedHere = archives.Count - orphans.Count;

            // Guard 1: on-disk archives but none tracked → misconfigured path / un-imported series, not orphans.
            if (!force && trackedHere == 0)
            {
                Log.Warn($"Skipping cleanup of '{library.LibraryName}' ({library.BasePath}): " +
                         $"{archives.Count} archive(s) on disk but 0 tracked. Refusing to wipe an untracked library (force=true to override).");
                continue;
            }

            // Guard 2: a majority looks orphaned → likely a partial DB, not reality.
            if (!force && orphans.Count > archives.Count * MaxDeleteFraction)
            {
                Log.Warn($"Skipping cleanup of '{library.LibraryName}' ({library.BasePath}): " +
                         $"{orphans.Count}/{archives.Count} archives appear orphaned (> {MaxDeleteFraction:P0}). Refusing (force=true to override).");
                continue;
            }

            foreach (string fullPath in orphans)
            {
                FileInfo fileInfo = new(fullPath);
                Log.Info($"{(dryRun ? "[DRY RUN] Would delete" : "Deleting")} orphaned file: {fullPath} ({fileInfo.Length / 1024.0 / 1024.0:F2} MB)");
                if (dryRun)
                {
                    deletedCount++;
                    deletedSize += fileInfo.Length;
                    continue;
                }
                try
                {
                    File.Delete(fullPath);
                    deletedCount++;
                    deletedSize += fileInfo.Length;
                }
                catch (Exception ex)
                {
                    Log.Error($"Failed to delete {fullPath}: {ex.Message}");
                }
            }
        }

        Log.Info($"Cleanup complete. {(dryRun ? "Found" : "Deleted")} {deletedCount} files ({deletedSize / 1024.0 / 1024.0:F2} MB).");
    }
}
