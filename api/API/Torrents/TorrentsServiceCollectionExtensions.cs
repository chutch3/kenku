using log4net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using API.Platform.Http;
using API.Torrents.Indexers;
using API.Sources;
using API.Chapters.Acquisition;

namespace API.Torrents;

/// <summary>
/// Registers the whole torrent module, so with the feature off none of it exists.
/// </summary>
public static class TorrentsServiceCollectionExtensions
{
    /// <summary>
    /// Registers the indexer search path (always) and the torrent acquisition path (when a download
    /// client is configured).
    ///
    /// The search path is ALWAYS registered: indexers are pushed in live by Prowlarr (the Mylar app
    /// contract), so the set can grow at runtime with no restart. <see cref="SyncedIndexerProvider"/>
    /// re-reads <see cref="KenkuSettings.SyncedIndexers"/> on every search, and
    /// <see cref="AggregateIndexerSearch"/> re-queries its providers per search. With zero indexers,
    /// search simply returns empty — harmless.
    ///
    /// The acquisition path (download client, release selector, acquirer, completion worker) is gated
    /// on <see cref="KenkuSettings.AnyDownloadClientConfigured"/>.
    /// </summary>
    public static IServiceCollection AddTorrents(this IServiceCollection services, KenkuSettings settings, ILog log)
    {
        // IClock is normally registered by the job runtime; TryAdd so this path also composes standalone.
        services.TryAddSingleton<API.Platform.IClock, API.Platform.SystemClock>();
        // IndexerCooldown is consumed by the Settings endpoint regardless of the torrent feature, so it
        // must be registered even when torrents are off — otherwise GET /v2/Settings 500s on its default.
        services.AddSingleton<IndexerCooldown>();

        // Master switch: with the torrent feature off, register no search source / acquirer — torrents
        // simply don't exist until the download/import flow is designed. Restart to flip.
        if (!settings.TorrentEnabled)
        {
            log.Info("Torrent feature disabled (KenkuSettings.TorrentEnabled is false). Skipping torrent registration.");
            return services;
        }

        // ---- Search path (always on when the feature is enabled) ----

        // Manually-added indexers. The provider reads settings live, so we always register it — one
        // added from the Settings UI takes effect with no restart.
        services.AddSingleton<IIndexerProvider>(sp =>
            new ConfiguredIndexerProvider(
                new HttpClient(sp.GetRequiredService<RateLimitHandler>(), disposeHandler: false),
                settings, sp.GetRequiredService<IndexerCooldown>()));

        // Prowlarr-synced indexers. The provider reads settings live, so we always register it.
        services.AddSingleton<IIndexerProvider>(sp =>
            new SyncedIndexerProvider(
                new HttpClient(sp.GetRequiredService<RateLimitHandler>(), disposeHandler: false),
                settings, sp.GetRequiredService<IndexerCooldown>()));

        services.AddSingleton<IIndexerClient>(sp =>
            new AggregateIndexerSearch(sp.GetServices<IIndexerProvider>()));

        // The user-facing torrent-backed series source. Registering it as a SeriesSource makes it
        // appear in search + chapter discovery; its Kind=Torrent routes chapters through the acquirer.
        services.AddSingleton<SeriesSource>(sp =>
            new IndexerBackedSeriesSource(sp.GetRequiredService<IIndexerClient>(), settings,
                sp.GetRequiredService<API.Platform.Http.IHttpRequester>()));

        // ---- Acquisition path (gated on a configured download client) ----

        if (!settings.AnyDownloadClientConfigured)
        {
            log.Info("Torrent acquisition path disabled (no enabled download client configured). Search path is active.");
            return services;
        }

        log.Info("A download client is configured — registering torrent acquisition path.");

        services.AddSingleton<IDownloadClientFactory>(sp =>
            new DownloadClientFactory(() =>
                new HttpClient(sp.GetRequiredService<RateLimitHandler>(), disposeHandler: false)));

        services.AddSingleton<IDownloadClient>(sp =>
            sp.GetRequiredService<IDownloadClientFactory>().SelectActive(settings)
            ?? throw new InvalidOperationException("No enabled download client is configured."));

        // Transient, so each download job sees the release-selection settings as they are now —
        // a PATCH from the settings page takes effect without a restart.
        services.AddTransient(_ => new ReleaseSelector
        {
            MinSeeders = settings.ReleaseMinSeeders,
            PreferredTokens = settings.ReleasePreferredTokens,
            BlockedTokens = settings.ReleaseBlockedTokens
        });

        services.AddTransient<IChapterAcquirer>(sp =>
            new TorrentAcquirer(
                sp.GetRequiredService<IIndexerClient>(),
                sp.GetRequiredService<IDownloadClient>(),
                sp.GetRequiredService<ReleaseSelector>(),
                new TorrentAcquirerSettings(settings.TorrentStagingDirectory, settings.IndexerComicCategories)));

        services.AddScoped<TorrentFinalizationService>();
        services.AddReconciler<TorrentDownloadReconciler>(TimeSpan.FromSeconds(10));
        services.AddReconciler<TorrentCompletionReconciler>(TimeSpan.FromSeconds(30));
        services.AddJobHandler<FinalizeTorrentHandler>(FinalizeTorrentHandler.Type);
        services.AddJobHandler<FinalizePackHandler>(FinalizePackHandler.Type);

        return services;
    }
}
