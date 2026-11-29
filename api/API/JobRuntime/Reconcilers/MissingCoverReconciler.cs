using API.JobRuntime.Interfaces;
using API.JobRuntime.Handlers;
using API.Schema.JobsContext;
using API.Schema.SeriesContext;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace API.JobRuntime.Reconcilers;

/// <summary>
/// Periodically enqueues a <see cref="DownloadCoverHandler"/> job for each wanted series whose cover is
/// not in the cache. Covers are fetched once; a cached cover is never refetched.
/// </summary>
public class MissingCoverReconciler(IServiceScopeFactory scopeFactory, IClock clock, IConfiguration configuration)
    : Reconciler(scopeFactory, configuration)
{
    protected override TimeSpan Interval => TimeSpan.FromHours(6);

    public static string DedupKey(string seriesKey) => $"cover:{seriesKey}";

    protected override Task TickAsync(IServiceProvider scope, CancellationToken ct) =>
        ScanAndEnqueueAsync(
            scope.GetRequiredService<SeriesContext>(),
            scope.GetRequiredService<IJobStore>(),
            scope.GetRequiredService<KenkuSettings>().CoverImageCacheOriginal,
            clock.UtcNow, ct);

    /// <summary>Enqueues one cover-download job per wanted series with no cached cover, deduped.</summary>
    public static async Task<int> ScanAndEnqueueAsync(SeriesContext series, IJobStore store, string coverCacheDirectory, DateTime now, CancellationToken ct)
    {
        // Skip sources whose series has no cover URL (e.g. indexer/torrent-sourced): there is nothing to
        // download, so enqueuing would only create jobs that fail their way to NeedsAttention.
        var sources = await series.SeriesSourceIds
            .Where(m => m.UseForDownload && m.Obj.CoverUrl != null && m.Obj.CoverUrl != "")
            .Select(m => new { m.Key, m.ObjId, m.Obj.CoverFileNameInCache })
            .ToListAsync(ct);

        var missing = sources
            .Where(s => s.CoverFileNameInCache is null || !File.Exists(Path.Join(coverCacheDirectory, s.CoverFileNameInCache)))
            .GroupBy(s => s.ObjId)
            .Select(g => g.First())
            .ToList();

        foreach (var source in missing)
            await store.EnqueueAsync(new Job(DownloadCoverHandler.Type,
                DownloadCoverHandler.PayloadFor(source.Key), now,
                resourceKey: source.ObjId, dedupKey: DedupKey(source.ObjId)), ct);

        return missing.Count;
    }
}
