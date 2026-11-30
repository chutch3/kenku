using API.JobRuntime.Interfaces;
using API.JobRuntime.Handlers;
using API.Schema.JobsContext;
using API.Schema.SeriesContext;
using Microsoft.EntityFrameworkCore;

namespace API.JobRuntime.Reconcilers;

public class MissingCoverScanner(SeriesContext series, IJobStore store, KenkuSettings settings, IClock clock) : IReconcilerScan
{
    public static string DedupKey(string seriesKey) => $"cover:{seriesKey}";

    public async Task ScanAsync(CancellationToken ct)
    {
        // Skip sources whose series has no cover URL (e.g. indexer/torrent-sourced): there is nothing to
        // download, so enqueuing would only create jobs that fail their way to NeedsAttention.
        var sources = await series.SeriesSourceIds
            .Where(m => m.UseForDownload && m.Obj.CoverUrl != null && m.Obj.CoverUrl != "")
            .Select(m => new { m.Key, m.ObjId, m.Obj.CoverFileNameInCache })
            .ToListAsync(ct);

        var missing = sources
            .Where(s => s.CoverFileNameInCache is null
                        || !File.Exists(Path.Join(settings.CoverImageCacheOriginal, s.CoverFileNameInCache)))
            // The cover URL belongs to the series, so one job per series; one per source would refetch the same image.
            .GroupBy(s => s.ObjId)
            .Select(g => g.First())
            .ToList();

        foreach (var source in missing)
            await store.EnqueueAsync(new Job(DownloadCoverHandler.Type,
                DownloadCoverHandler.PayloadFor(source.Key), clock.UtcNow,
                resourceKey: source.ObjId, dedupKey: DedupKey(source.ObjId)), ct);
    }
}
