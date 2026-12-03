using API.Notifications;
using API.Schema.ActionsContext;
using API.Schema.LibraryContext;
using API.Schema.NotificationsContext;
using API.Schema.SeriesContext;
using API.Schema.SeriesContext.MetadataFetchers;
using API;
using API.Discovery;
using API.Library;
using API.Library.Kavita;
using API.Library.Komga;
using API.Library.Layout;
using API.Maintenance;
using API.Platform;
using API.Platform.Http;
using API.Torrents;
using API.Jobs;
using API.Sources;
using API.Sources.Comics;
using API.Sources.Manga;
using API.Catalog.Covers;
using API.Catalog.Metadata;
using API.Catalog;
using API.Chapters;
using API.Chapters.Acquisition;
using API.Volumes;
using API.Volumes.Matching;
using API.Metadata;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;

namespace API;

/// <summary>One layer per method, called from Program.cs — registration lives here, not inline.</summary>
public static class ApplicationServiceCollectionExtensions
{
    /// <summary>The five DbContexts against the shared Postgres connection.</summary>
    public static IServiceCollection AddKenkuDatabase(this IServiceCollection services)
    {
        NpgsqlConnectionStringBuilder connectionStringBuilder = new()
        {
            Host = Constants.PostgresHost,
            Database = Constants.PostgresDb,
            Username = Constants.PostgresUser,
            Password = Constants.PostgresPassword,
            ConnectionLifetime = 300,
            Timeout = Constants.PostgresConnectionTimeout,
            ReadBufferSize = 65536,
            WriteBufferSize = 65536,
            CommandTimeout = Constants.PostgresCommandTimeout,
            ApplicationName = "Kenku"
        };

        services.AddDbContext<SeriesContext>(options =>
            options.UseNpgsql(connectionStringBuilder.ConnectionString, SeriesContextOptions.Configure));
        services.AddDbContext<NotificationsContext>(options =>
            options.UseNpgsql(connectionStringBuilder.ConnectionString));
        services.AddDbContext<LibraryContext>(options =>
            options.UseNpgsql(connectionStringBuilder.ConnectionString));
        services.AddDbContext<ActionsContext>(options =>
            options.UseNpgsql(connectionStringBuilder.ConnectionString));
        services.AddDbContext<Schema.JobsContext.JobsContext>(options =>
            options.UseNpgsql(connectionStringBuilder.ConnectionString));
        services.AddDbContext<Schema.DiscoveryContext.DiscoveryContext>(options =>
            options.UseNpgsql(connectionStringBuilder.ConnectionString));
        return services;
    }

    /// <summary>The scrape-site connectors. Registered as the base SeriesSource so DI groups them;
    /// the indexer-backed source registers separately in AddTorrentAcquisitionPath.</summary>
    public static IServiceCollection AddKenkuConnectors(this IServiceCollection services)
    {
        services.AddSingleton<SeriesSource, Global>();
        services.AddSingleton<SeriesSource, AsuraComic>();
        services.AddSingleton<SeriesSource, Comix>();
        services.AddSingleton<SeriesSource, ComicHubFree>();
        services.AddSingleton<SeriesSource, GetComics>();
        services.AddSingleton<SeriesSource, MangaDex>();
        services.AddSingleton<SeriesSource, Mangaworld>();
        services.AddSingleton<SeriesSource, WeebCentral>();
        services.AddSingleton<SourceRegistry>();
        return services;
    }

    public static IServiceCollection AddMetadataFetchers(this IServiceCollection services, KenkuSettings settings)
    {
        services.AddSingleton<JikanDotNet.IJikan>(new JikanDotNet.Jikan());
        services.AddSingleton<MetadataFetcher, MyAnimeList>();
        // Metron comic metadata: client reads creds from settings; the fetcher always appears in the list
        // and degrades gracefully (returns nothing) when unconfigured.
        services.AddSingleton<IMetronClient>(sp =>
        {
            var rl = sp.GetRequiredService<RateLimitHandler>();
            return new MetronClient(new HttpClient(rl, disposeHandler: false), settings);
        });
        services.AddSingleton<MetadataFetcher>(sp => new Metron(sp.GetRequiredService<IMetronClient>()));
        return services;
    }

    /// <summary>One chapter acquirer per AcquisitionKind (the torrent acquirer is gated, in AddTorrentAcquisitionPath).</summary>
    public static IServiceCollection AddChapterAcquirers(this IServiceCollection services)
    {
        services.AddSingleton<IChapterAcquirer, ImageListAcquirer>();
        services.AddSingleton<IChapterAcquirer>(sp =>
        {
            // Stream archives through the same rate limiting and challenge recovery as source requests.
            return new DirectArchiveAcquirer(sp.GetRequiredService<IHttpRequester>());
        });
        return services;
    }

    /// <summary>Volume/search metadata resolvers, each on its own typed HttpClient.</summary>
    public static IServiceCollection AddMetadataResolvers(this IServiceCollection services)
    {
        services.AddHttpClient<MangaDexVolumeResolver>();
        services.AddSingleton<IMangaDexVolumeResolver>(sp => sp.GetRequiredService<MangaDexVolumeResolver>());
        services.AddHttpClient<WikipediaVolumeResolver>();
        services.AddSingleton<IVolumeResolver>(sp => sp.GetRequiredService<WikipediaVolumeResolver>());
        services.AddHttpClient<MangaDexSearchService>();
        services.AddSingleton<IMangaDexSearchService>(sp => sp.GetRequiredService<MangaDexSearchService>());
        services.AddHttpClient<AniListSearchService>();
        services.AddSingleton<IAniListSearchService>(sp => sp.GetRequiredService<AniListSearchService>());
        return services;
    }

    /// <summary>
    /// The domain services job handlers and controllers resolve. Scoped, so a service created inside a
    /// job's scope shares that scope's DbContexts and job store (§4.1 — one fresh context per job).
    /// </summary>
    public static IServiceCollection AddKenkuServices(this IServiceCollection services)
    {
        services.AddSingleton<INotificationDispatcher, DbNotificationDispatcher>();
        services.AddHttpClient<NotificationSender>(c => c.SetUserAgent(KenkuSettings.DefaultUserAgent));
        services.AddHttpClient<ILibraryServerClient, KavitaClient>();
        services.AddHttpClient<ILibraryServerClient, KomgaClient>();
        services.AddSingleton<IChapterThumbnailService, ChapterThumbnailService>();
        services.AddSingleton<ILibraryLayoutResolver, LibraryLayoutResolver>();
        services.AddScoped<ChapterDownloadService>();
        services.AddScoped<ChapterFilePlacementService>();
        services.AddScoped<CleanupService>();
        services.AddScoped<CoverDownloadService>();
        services.AddScoped<LibraryService>();
        services.AddScoped<DownloadStateService>();
        services.AddScoped<ChapterService>();
        services.AddScoped<SeriesService>();
        services.AddScoped<TorrentFinalizationService>();
        services.AddScoped<VolumeBundler>();
        services.AddSingleton<ICoverColorDetector, ArchiveCoverColorDetector>();
        services.AddScoped<ColorVolumeHeuristic>();
        services.AddScoped<SeriesMatcher>();
        services.AddScoped<ExactVolumeSources>();
        services.AddScoped<VolumeService>();

        // Discovery rails: edge clients own their HTTP; results cache for an hour per rail.
        services.AddSingleton<API.Discovery.DiscoveryCache>();
        services.AddHttpClient<API.Sources.AniList.IAniListClient, API.Sources.AniList.AniListClient>();
        // AniList's shelves as Discover rails — a standalone IDiscoveryRailProvider (AniList isn't a connector).
        services.AddSingleton<API.Discovery.IDiscoveryRailProvider, API.Discovery.AniListRailProvider>();
        services.AddHttpClient<API.Discovery.IRedditFeedClient, API.Discovery.Reddit.RedditFeedClient>(
            API.Discovery.Reddit.RedditFeedClient.ConfigureClient);
        services.AddSingleton<Kenku>();
        return services;
    }

    /// <summary>Registers <typeparamref name="THandler"/> as the scoped handler for <paramref name="jobType"/>.</summary>
    public static IServiceCollection AddJobHandler<THandler>(this IServiceCollection services, string jobType)
        where THandler : class, IJobHandler
    {
        services.AddScoped<THandler>();
        services.AddSingleton(new JobHandlerRegistration(jobType, sp => sp.GetRequiredService<THandler>()));
        return services;
    }

    /// <summary>The job runtime: clock, registries, every handler, the EF store, dispatcher and worker pool.</summary>
    public static IServiceCollection AddJobRuntime(this IServiceCollection services, KenkuSettings settings)
    {
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<HandlerRegistry>();
        services.AddSingleton<RunningJobRegistry>();
        services.AddJobHandler<ReconcileVolumeBundleHandler>(ReconcileVolumeBundleHandler.Type);
        services.AddJobHandler<ResolveSeriesVolumesHandler>(ResolveSeriesVolumesHandler.Type);
        services.AddJobHandler<DownloadChapterHandler>(DownloadChapterHandler.Type);
        services.AddJobHandler<RefreshLibrariesHandler>(RefreshLibrariesHandler.Type);
        services.AddJobHandler<SyncSeriesChaptersHandler>(SyncSeriesChaptersHandler.Type);
        services.AddJobHandler<CleanupHandler>(CleanupHandler.Type);
        services.AddJobHandler<RefreshExternalMetadataHandler>(RefreshExternalMetadataHandler.Type);
        services.AddJobHandler<SendNotificationsHandler>(SendNotificationsHandler.Type);
        services.AddJobHandler<PlaceChapterFileHandler>(PlaceChapterFileHandler.Type);
        services.AddJobHandler<DownloadCoverHandler>(DownloadCoverHandler.Type);
        services.AddJobHandler<VerifyDownloadStateHandler>(VerifyDownloadStateHandler.Type);
        services.AddJobHandler<MoveDataHandler>(MoveDataHandler.Type);
        services.AddJobHandler<RefreshDiscoveryFeedHandler>(RefreshDiscoveryFeedHandler.Type);
        services.AddScoped<IJobStore, EfJobStore>();
        services.AddScoped<SeriesJobs>();
        // Overall download concurrency is bounded by MaxConcurrentDownloads (per-host rate limiting is
        // separate, in RateLimitHandler); per-series fairness comes from the dispatcher's per-resource cap.
        services.AddScoped(sp => new Dispatcher(
            sp.GetRequiredService<IJobStore>(),
            sp.GetRequiredService<HandlerRegistry>(),
            sp.GetRequiredService<IServiceScopeFactory>(),
            sp.GetRequiredService<IClock>(),
            globalCap: Math.Max(1, settings.MaxConcurrentDownloads),
            running: sp.GetRequiredService<RunningJobRegistry>()));
        services.AddHostedService<JobPoolService>();
        return services;
    }

    public static IServiceCollection AddReconciler<TReconciler>(this IServiceCollection services, TimeSpan interval)
        where TReconciler : class, IReconciler
    {
        services.AddScoped<TReconciler>();
        return services.AddPeriodicTask(typeof(TReconciler).Name, interval,
            (scope, ct) => scope.GetRequiredService<TReconciler>().ReconcileAsync(ct));
    }

    public static IServiceCollection AddSchedule(this IServiceCollection services, string name, TimeSpan interval,
        Func<ScheduledJobs, CancellationToken, Task> enqueue)
    {
        services.TryAddScoped<ScheduledJobs>();
        return services.AddPeriodicTask($"schedule:{name}", interval,
            (scope, ct) => enqueue(scope.GetRequiredService<ScheduledJobs>(), ct));
    }

    /// <summary>The jobs that run on a timer, with no state to compare first.</summary>
    public static IServiceCollection AddSchedules(this IServiceCollection services)
    {
        services.AddSchedule("discovery-feed", TimeSpan.FromHours(1), (jobs, ct) => jobs.RefreshDiscoveryFeedAsync(ct));

        foreach (CleanupKind kind in Enum.GetValues<CleanupKind>())
            services.AddSchedule($"cleanup:{kind}", TimeSpan.FromHours(1), (jobs, ct) => jobs.CleanupAsync(kind, ct));

        if (Constants.UpdateChaptersDownloadedBeforeStarting)
            services.AddSchedule("verify-download-state", TimeSpan.FromDays(1), (jobs, ct) => jobs.VerifyDownloadStateAsync(ct));

        return services;
    }

    private static IServiceCollection AddPeriodicTask(this IServiceCollection services, string name, TimeSpan interval,
        Func<IServiceProvider, CancellationToken, Task> tick)
    {
        services.AddSingleton(new PeriodicTask(name, interval, tick));
        services.AddHostedService<PeriodicTaskRunner>();
        return services;
    }

    /// <summary>The hosted reconcilers — the level-triggered backstops that turn drift into jobs.</summary>
    public static IServiceCollection AddReconcilers(this IServiceCollection services)
    {
        services.AddReconciler<VolumeBundleReconciler>(TimeSpan.FromMinutes(5));
        services.AddReconciler<VolumeResolutionReconciler>(TimeSpan.FromDays(1));
        services.AddReconciler<DownloadReconciler>(TimeSpan.FromSeconds(10));
        services.AddReconciler<SeriesChapterSyncReconciler>(Constants.CheckForNewChaptersInterval);
        services.AddReconciler<MetadataRefreshReconciler>(TimeSpan.FromHours(12));
        services.AddReconciler<NotificationReconciler>(Constants.NotificationSendInterval);
        services.AddReconciler<ChapterFilePlacementReconciler>(TimeSpan.FromMinutes(5));
        services.AddReconciler<MissingCoverReconciler>(TimeSpan.FromHours(6));
        return services;
    }
}
