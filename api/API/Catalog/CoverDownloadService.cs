using API.Schema.ActionsContext;
using API.Schema.ActionsContext.Actions;
using API.Schema.SeriesContext;
using API;
using API.Catalog.Sources;
using log4net;
using Microsoft.EntityFrameworkCore;

namespace API.Catalog;

/// <summary>How a cover refresh ended; the job records this so a missing cover is explainable.</summary>
public enum CoverOutcome
{
    Cached,
    /// <summary>The source has no cover URL — linking MyAnimeList/Metron backfills one.</summary>
    NoCoverUrl,
    SourceMissing,
    FetchFailed
}

/// <summary>
/// Downloads and caches the cover image for a series source and records a CoverDownloadedActionRecord —
/// the logic formerly in DownloadCoverFromSourceWorker. Idempotent: a cover already in the cache is not
/// fetched again unless the download is a refresh.
/// </summary>
public class CoverDownloadService(IEnumerable<SeriesSource> connectors, KenkuSettings settings)
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(CoverDownloadService));

    /// <param name="refresh">Re-resolve the cover from the source first, and replace the cached copy.</param>
    public async Task<CoverOutcome> DownloadAsync(SeriesContext seriesContext, ActionsContext actionsContext, string sourceIdKey, CancellationToken ct,
        bool refresh = false)
    {
        if (await seriesContext.SeriesSourceIds
                .Include(id => id.Obj)
                .FirstOrDefaultAsync(c => c.Key == sourceIdKey, ct) is not { } mangaConnectorId)
        {
            Log.Error($"Could not get SourceId {sourceIdKey}.");
            return CoverOutcome.SourceMissing;
        }

        SeriesSource? seriesSource = connectors.FirstOrDefault(c =>
            c.Name.Equals(mangaConnectorId.SeriesSourceName, StringComparison.InvariantCultureIgnoreCase));
        if (seriesSource is null)
        {
            Log.Error($"Could not get SeriesSource for {mangaConnectorId.SeriesSourceName}.");
            return CoverOutcome.SourceMissing;
        }

        if (refresh)
        {
            // A failed lookup still re-downloads the stored URL; SetCover never replaces a user-chosen cover.
            try
            {
                if (await seriesSource.GetSeriesFromId(mangaConnectorId.IdOnConnectorSite) is ({ } fresh, _))
                    mangaConnectorId.Obj.SetCover(fresh.CoverUrl, CoverSource.Connector);
            }
            catch (Exception e)
            {
                Log.WarnFormat("Could not re-resolve the cover for {0}: {1}", mangaConnectorId.Obj.Name, e.Message);
            }
        }

        // Indexer/torrent-sourced series arrive with no cover URL; there is nothing to fetch and the
        // download path would dereference the empty URL. Skip cleanly instead of failing the job.
        if (string.IsNullOrWhiteSpace(mangaConnectorId.Obj.CoverUrl))
        {
            Log.DebugFormat("No cover URL for {0}; skipping cover download.", sourceIdKey);
            return CoverOutcome.NoCoverUrl;
        }

        if (!refresh && mangaConnectorId.Obj.CoverFileNameInCache is { } cached
            && File.Exists(Path.Join(settings.CoverImageCacheOriginal, cached)))
            return CoverOutcome.Cached;

        string? coverFileName = await seriesSource.SaveCoverImageToCache(mangaConnectorId);
        if (coverFileName is null)
        {
            Log.Error($"Could not get Cover for SourceId {sourceIdKey}.");
            return CoverOutcome.FetchFailed;
        }

        mangaConnectorId.Obj.CoverFileNameInCache = coverFileName;
        if (await seriesContext.Sync(ct, typeof(CoverDownloadService), nameof(DownloadAsync)) is { success: false } seriesError)
            Log.Error($"Failed to save database changes: {seriesError.exceptionMessage}");

        actionsContext.Actions.Add(new CoverDownloadedActionRecord(mangaConnectorId.Obj, coverFileName));
        if (await actionsContext.Sync(ct, typeof(CoverDownloadService), nameof(DownloadAsync)) is { success: false } actionsError)
            Log.Error($"Failed to save database changes: {actionsError.exceptionMessage}");

        return CoverOutcome.Cached;
    }
}
