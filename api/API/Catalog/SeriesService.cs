using API.Schema.SeriesContext.MetadataFetchers;
using API.Schema.ActionsContext;
using API.Schema.ActionsContext.Actions;
using API.Schema.JobsContext;
using API.Schema.SeriesContext;
using API.Platform;
using API.Torrents;
using API.Jobs;
using API.Sources;
using API.Library.Layout;
using API;
using Microsoft.EntityFrameworkCore;

namespace API.Catalog;

public enum ChangeLibraryStatus
{
    Ok,
    LibraryNotFound,
    SeriesNotFound,
    ConnectorNotFound,
    ConnectorSeriesNotFound,
    SaveFailed
}

/// <summary>
/// The add/move-to-library workflow: import the series from its connector when it isn't known yet,
/// track it, optionally enable the originating source (the one-decision add flow), queue moves for
/// already-downloaded files when the library changes, and queue cover + chapter sync so a freshly
/// added series is never an empty shell. Deletion is the mirror: the series goes, and so does its
/// operational residue (outstanding jobs, tagged torrents).
/// </summary>
public class SeriesService(SourceRegistry sources, IJobStore jobStore, IClock clock, SeriesJobs seriesJobs,
    Jobs.RunningJobRegistry running, IEnumerable<MetadataFetcher> metadataFetchers, IDownloadClient? downloadClient = null)
{
    private static readonly log4net.ILog Log = log4net.LogManager.GetLogger(typeof(SeriesService));

    /// <summary>
    /// Deletes the series and sweeps what would otherwise outlive it: jobs keyed on the series are
    /// cancelled/removed (a leftover job retries against vanished SourceIds into a ghost
    /// NeedsAttention row), and torrents tagged with its chapter source-ids are released from the
    /// download client (best-effort — the client may be down or the torrent already gone).
    /// </summary>
    public async Task<bool> DeleteAsync(SeriesContext context, Schema.JobsContext.JobsContext jobsContext,
        string seriesId, CancellationToken ct)
    {
        if (await context.Series.FirstOrDefaultAsync(m => m.Key == seriesId, ct) is not { } manga)
            return false;

        // Only torrent-kind sources tag the download client, and each Remove is an HTTP round-trip —
        // sweeping every scrape/archive chapter made deleting a long series take minutes.
        List<string> torrentConnectorNames = sources.All
            .Where(c => c.Kind == AcquisitionKind.Torrent).Select(c => c.Name.ToLower()).ToList();
        List<string> torrentTags = await context.ChapterSourceIds
            .Where(id => id.Obj.ParentSeriesId == seriesId && torrentConnectorNames.Contains(id.SeriesSourceName.ToLower()))
            .Select(id => id.Key)
            .ToListAsync(ct);

        List<string> runningJobKeys = await jobsContext.JobQueue
            .Where(j => j.ResourceKey == seriesId && j.Status == JobStatus.Running)
            .Select(j => j.Key)
            .ToListAsync(ct);
        foreach (string jobKey in runningJobKeys)
            running.Cancel(jobKey);
        await jobsContext.JobQueue
            .Where(j => j.ResourceKey == seriesId && j.Status != JobStatus.Running)
            .ExecuteDeleteAsync(ct);

        if (downloadClient is not null)
            foreach (string tag in torrentTags)
            {
                try { await downloadClient.Remove(tag, deleteData: false, ct); }
                catch (Exception e) { Log.Warn($"Could not release torrent '{tag}': {e.Message}"); }
            }

        context.Remove(manga);
        await context.Sync(ct, GetType(), "Delete Series");
        return true;
    }

    public async Task<(ChangeLibraryStatus status, string? error)> ChangeLibraryAsync(
        SeriesContext context, ActionsContext actionsContext, string seriesId, string libraryId,
        string? connectorName, string? connectorSeriesId, bool download, CancellationToken ct, string? coverUrl = null,
        LibraryLayout? layout = null)
    {
        if (await context.FileLibraries.FirstOrDefaultAsync(l => l.Key == libraryId, ct) is not { } library)
            return (ChangeLibraryStatus.LibraryNotFound, null);

        var manga = await context.Series
            .Include(m => m.Library)
            .Include(m => m.SourceIds)
            .Include(m => m.Chapters)
            .ThenInclude(c => c.SourceIds)
            .FirstOrDefaultAsync(m => m.Key == seriesId, ct);

        if (manga is null)
        {
            if (string.IsNullOrWhiteSpace(connectorName) || string.IsNullOrWhiteSpace(connectorSeriesId))
                return (ChangeLibraryStatus.SeriesNotFound, null);

            if (sources.Find(connectorName) is not { } connector)
                return (ChangeLibraryStatus.ConnectorNotFound, null);

            if (await connector.GetSeriesFromId(connectorSeriesId) is not ({ } m, { } id))
                return (ChangeLibraryStatus.ConnectorSeriesNotFound, null);

            if (await context.UpsertSeries(m, id, ct) is not { } added)
                return (ChangeLibraryStatus.SaveFailed, "Could not add Series to context");

            manga = added.manga;

            // Added from Discover: the user picked it seeing the feed cover, so seed that as a User-ranked
            // cover. F4-A precedence then keeps it from being swapped out by the connector on the first sync.
            if (!string.IsNullOrWhiteSpace(coverUrl))
                manga.SetCover(coverUrl, CoverSource.User);

            // Apply the on-disk layout the user chose at add-time (manga only; the form hides it for comics).
            if (layout is { } chosenLayout)
                manga.LibraryLayout = chosenLayout;
        }

        manga.IsTracked = true;

        // Adding from a search result is one decision: with download=true the originating source is
        // enabled here and now (the source toggle remains the per-source control afterwards); either
        // way cover + chapter sync queue immediately so the series is never an empty shell.
        SourceId<Series>? addedFrom = connectorName is null ? null
            : manga.SourceIds.FirstOrDefault(id => id.SeriesSourceName.Equals(connectorName, StringComparison.InvariantCultureIgnoreCase));
        if (download && addedFrom is not null)
        {
            addedFrom.UseForDownload = true;
            // A chapter's SourceIds can load null (SeriesIncludeAll doesn't ThenInclude them, and
            // SplitQuery leaves an unloaded collection nav null rather than empty) — guard before Where.
            foreach (SourceId<Chapter> chId in manga.Chapters.SelectMany(ch => ch.SourceIds ?? [])
                         .Where(chId => chId.SeriesSourceName.Equals(connectorName, StringComparison.InvariantCultureIgnoreCase)))
                chId.UseForDownload = true;
        }

        async Task EnqueueAddJobs()
        {
            if (addedFrom is not null)
                await seriesJobs.EnqueueCoverAndSyncAsync(addedFrom, ct);
        }

        if (manga.LibraryId == library.Key)
        {
            await context.Sync(ct, GetType(), "Track Series");
            await EnqueueAddJobs();
            return (ChangeLibraryStatus.Ok, null);
        }

        Dictionary<Chapter, string?> oldPaths = manga.Chapters.Where(ch => ch.Downloaded).ToDictionary(ch => ch, ch => ch.FullArchiveFilePath);
        manga.Library = library;
        Dictionary<Chapter, string?> newPaths = oldPaths.ToDictionary(kv => kv.Key, kv => kv.Key.FullArchiveFilePath);
        foreach (var kv in oldPaths)
            await jobStore.EnqueueAsync(new Job(
                MoveDataHandler.Type,
                MoveDataHandler.PayloadFor(kv.Value!, newPaths[kv.Key]!), clock.UtcNow,
                dedupKey: MoveDataHandler.DedupKey(newPaths[kv.Key]!)), ct);

        if (await context.Sync(ct, GetType(), "Move Series") is { success: false } mangaContextResult)
            return (ChangeLibraryStatus.SaveFailed, mangaContextResult.exceptionMessage);

        await EnqueueAddJobs();

        actionsContext.Actions.Add(new LibraryMovedActionRecord(manga, library));
        if (await actionsContext.Sync(ct, GetType(), "Move Series") is { success: false } actionsContextResult)
            return (ChangeLibraryStatus.SaveFailed, actionsContextResult.exceptionMessage);

        return (ChangeLibraryStatus.Ok, null);
    }

    /// <summary>
    /// Refreshes one series' external metadata: runs each of its <see cref="MetadataEntry"/>'s fetcher and
    /// records the update.
    /// </summary>
    public async Task RefreshMetadataAsync(SeriesContext seriesContext, ActionsContext actionsContext, string seriesId, CancellationToken ct)
    {
        List<MetadataEntry> entries = await seriesContext.MetadataEntries
            .Include(e => e.Series)
            .Where(e => e.SeriesId == seriesId)
            .ToListAsync(ct);

        Log.DebugFormat("Updating metadata for {0} ({1} entries)...", seriesId, entries.Count);

        foreach (MetadataEntry entry in entries)
        {
            if (metadataFetchers.FirstOrDefault(f => f.Name == entry.MetadataFetcherName) is not { } fetcher)
                continue;

            await fetcher.UpdateMetadata(entry, seriesContext, ct);
            actionsContext.Actions.Add(new MetadataUpdatedActionRecord(entry.Series, fetcher));
        }

        if (await seriesContext.Sync(ct, typeof(SeriesService), nameof(RefreshMetadataAsync)) is { success: false } e)
            Log.ErrorFormat("Failed to save database changes: {0}", e.exceptionMessage);
        if (await actionsContext.Sync(ct, typeof(SeriesService), "Metadata Updated") is { success: false } ae)
            Log.ErrorFormat("Failed to save database changes: {0}", ae.exceptionMessage);
    }

    /// <summary>
    /// Builds the per-series operational rollup — actual download progress, live job counts (the resource
    /// key is the series for series-scoped jobs), and the most recent failure — the read model the library
    /// badge derives its state from.
    /// </summary>
    public async Task<List<Dtos.SeriesRollup>> GetRollupAsync(SeriesContext series, JobsContext jobsContext,
        ActionsContext actionsContext, CancellationToken ct)
    {
        List<string> seriesKeys = await series.Series.Select(s => s.Key).ToListAsync(ct);

        var chapterStats = await series.Chapters
            .Where(c => c.SourceIds.Any(s => s.UseForDownload))
            .GroupBy(c => c.ParentSeriesId)
            .Select(g => new { SeriesId = g.Key, Wanted = g.Count(), Downloaded = g.Count(c => c.Downloaded || c.IsBundled) })
            .ToListAsync(ct);

        // The queue is pruned to a retention window, so loading the live rows is bounded.
        var jobs = await jobsContext.JobQueue
            .Where(j => j.ResourceKey != null && j.Status != JobStatus.Succeeded && j.Status != JobStatus.Cancelled)
            .ToListAsync(ct);

        var lastSyncs = await actionsContext.Actions.OfType<ChaptersRetrievedActionRecord>()
            .GroupBy(r => r.SeriesId)
            .Select(g => g.OrderByDescending(r => r.PerformedAt).First())
            .ToListAsync(ct);

        return seriesKeys.Select(key =>
        {
            var chapters = chapterStats.FirstOrDefault(c => c.SeriesId == key);
            var seriesJobs = jobs.Where(j => j.ResourceKey == key).ToList();
            var sync = lastSyncs.FirstOrDefault(r => r.SeriesId == key);
            string? lastError = seriesJobs
                .Where(j => j.Error != null)
                .OrderByDescending(j => j.FinishedAt ?? j.StartedAt ?? j.CreatedAt)
                .Select(j => j.Error)
                .FirstOrDefault();
            return new Dtos.SeriesRollup(key, chapters?.Wanted ?? 0, chapters?.Downloaded ?? 0,
                seriesJobs.Count(j => j.Status == JobStatus.Queued),
                seriesJobs.Count(j => j.Status == JobStatus.Running),
                seriesJobs.Count(j => j.Status == JobStatus.NeedsAttention),
                lastError, sync?.PerformedAt, sync?.ChapterCount);
        }).ToList();
    }

    /// <summary>
    /// Deletes the series and chapter source ids of connectors that no longer exist. The series ids are written
    /// to a file in the working directory first, so a series detached from its source is not lost silently.
    /// </summary>
    public async Task RemoveOrphanSourceIdsAsync(SeriesContext context, KenkuSettings settings, CancellationToken ct)
    {
        Log.Info("Cleaning up old connector-data...");
        string[] connectorNames = sources.All.Select(c => c.Name).ToArray();
        int deletedChapterIds = await context.ChapterSourceIds
            .Where(chId => connectorNames.All(n => n != chId.SeriesSourceName)).ExecuteDeleteAsync(ct);
        Log.InfoFormat("Deleted {0} chapterIds.", deletedChapterIds);

        // Series without a connector are written out before deletion, to not lose data.
        if (await context.SeriesSourceIds.Include(id => id.Obj)
                .Where(mcId => connectorNames.All(name => name != mcId.SeriesSourceName)).ToListAsync(ct) is { Count: > 0 } list)
        {
            string filePath = Path.Join(settings.WorkingDirectory, $"deletedSeries-{DateTime.UtcNow.Ticks}.txt");
            Log.DebugFormat("Writing deleted manga to {0}.", filePath);
            await File.WriteAllLinesAsync(filePath,
                list.Select(id => string.Join('-', id.SeriesSourceName, id.IdOnConnectorSite, id.Obj.Name, id.WebsiteUrl)), ct);
        }
        int deletedSeriesIds = await context.SeriesSourceIds
            .Where(mcId => connectorNames.All(name => name != mcId.SeriesSourceName)).ExecuteDeleteAsync(ct);
        Log.InfoFormat("Deleted {0} mangaIds.", deletedSeriesIds);

        if (await context.Sync(ct, typeof(SeriesService), nameof(RemoveOrphanSourceIdsAsync)) is { success: false } e)
            Log.ErrorFormat("Failed to save database changes: {0}", e.exceptionMessage);
    }

    /// <summary>
    /// Removes leftover series rows: untracked and not marked for download on any source. Tracked series are
    /// never touched, since "Add only" (watchlist) and Paused series have every source off by design and are
    /// not junk. Returns the error message when the save failed, otherwise null.
    /// </summary>
    public async Task<string?> RemoveNoDownloadSeriesAsync(SeriesContext context, CancellationToken ct)
    {
        List<Series> remove = await context.Series
            .Include(m => m.SourceIds)
            .Where(m => !m.IsTracked && !m.SourceIds.Any(id => id.UseForDownload))
            .ToListAsync(ct);

        context.RemoveRange(remove);

        return await context.Sync(ct, GetType(), nameof(RemoveNoDownloadSeriesAsync)) is { success: false } result
            ? result.exceptionMessage
            : null;
    }
}
