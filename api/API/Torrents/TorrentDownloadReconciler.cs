using API.Chapters.Acquisition;
using API.Jobs;
using API.Platform;
using API.Schema.SeriesContext;
using API.Sources;
using log4net;

namespace API.Torrents;

/// <summary>
/// The torrent half of <see cref="DownloadReconciler"/>: enqueues the same DownloadChapter job for every
/// missing chapter of a torrent source, except one whose torrent is already in the download client. Such a
/// chapter is not missing, it is in flight, and <see cref="TorrentCompletionReconciler"/> owns its completion.
/// Registered only when a download client is configured.
/// </summary>
public class TorrentDownloadReconciler(SeriesContext series, IJobStore store, IClock clock,
    IEnumerable<SeriesSource> connectors, KenkuSettings settings, IDownloadClient downloadClient) : IReconciler
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(TorrentDownloadReconciler));

    public async Task<int> ReconcileAsync(CancellationToken ct)
    {
        HashSet<string> torrentSourceNames = connectors
            .Where(c => c.Kind == AcquisitionKind.Torrent)
            .Select(c => c.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        DateTime now = clock.UtcNow;
        int enqueued = 0;
        foreach (SourceId<Chapter> chapterSourceId in (await ChapterDownloadService.GetMissingChapters(series, ct))
                     .Where(m => torrentSourceNames.Contains(m.SeriesSourceName)))
        {
            if (await InFlight(chapterSourceId, ct))
                continue;

            await DownloadReconciler.EnqueueAsync(store, chapterSourceId, now, settings.DownloadMaxAttempts, ct);
            enqueued++;
        }

        return enqueued;
    }

    private async Task<bool> InFlight(SourceId<Chapter> chapterSourceId, CancellationToken ct)
    {
        try
        {
            return await downloadClient.GetStatus(chapterSourceId.Key, ct) is DownloadStatus.Downloading or DownloadStatus.Completed;
        }
        catch (Exception e)
        {
            Log.Warn($"Could not query download client for {chapterSourceId.Key}: {e.Message}");
            return false;
        }
    }
}
