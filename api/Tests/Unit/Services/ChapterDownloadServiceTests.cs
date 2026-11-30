using API.Tests;
using API.Acquirers.Interfaces;
using API.Acquirers;
using API.JobRuntime.Interfaces;
using API.JobRuntime.Reconcilers;
using System.Text.Json;
using API.JobRuntime;
using API.JobRuntime.Handlers;
using API.Connectors;
using API.HttpRequesters;
using API.Schema.SeriesContext;
using API.Services;
using API.MetadataResolvers;
using API.MetadataResolvers.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Xunit;

namespace API.Tests.Unit.Services;

public class ChapterDownloadServiceTests
{
    /// <summary>A MemoryStream that records whether it was disposed.</summary>
    private sealed class TrackingStream : MemoryStream
    {
        public bool Disposed { get; private set; }

        public TrackingStream(byte[] buffer) : base(buffer.Length)
        {
            Write(buffer, 0, buffer.Length);
            Position = 0;
        }

        protected override void Dispose(bool disposing)
        {
            Disposed = true;
            base.Dispose(disposing);
        }

        public override ValueTask DisposeAsync()
        {
            Disposed = true;
            return base.DisposeAsync();
        }
    }

    private static async Task RunDownload(IServiceProvider sp, KenkuSettings settings, SeriesSource connector, string chapterKey,
        API.Notifications.Interfaces.INotificationDispatcher? dispatcher = null)
    {
        using var scope = sp.CreateScope();
        var p = scope.ServiceProvider;
        var service = new ChapterDownloadService(settings, [connector], p.GetRequiredService<IJobStore>(),
            p.GetRequiredService<IClock>(), [new ImageListAcquirer(settings)], new LibraryLayoutResolver(), dispatcher);
        await service.DownloadAsync(p.GetRequiredService<SeriesContext>(),
            p.GetRequiredService<API.Schema.ActionsContext.ActionsContext>(), chapterKey, CancellationToken.None);
    }

    [Fact]
    public async Task DoWorkInternal_DisposesSourceImageStream_AfterProcessing()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), "kenku-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        try
        {
            var settings = new KenkuSettings { AppData = tempRoot, ImageCompression = 40 }; // 40 => processing path
            var libraryPath = Path.Combine(tempRoot, "library");
            Directory.CreateDirectory(libraryPath);

            var options = new DbContextOptionsBuilder<SeriesContext>()
                .UseInMemoryDatabase(databaseName: "DownloadWorkerDispose-" + Guid.NewGuid().ToString("N"))
                .Options;
            using var context = new SeriesContext(options);

            var library = new FileLibrary(libraryPath, "Test Lib");
            context.FileLibraries.Add(library);
            var manga = new Series("Test Series", "Desc", "http://cover.com/c.jpg", SeriesReleaseStatus.Continuing,
                new List<Author>(), new List<SeriesTag>(), new List<Link>(), new List<AltTitle>(),
                library, 0f, 2024, "en");

            // Provide a cached cover so EnsureCoverInPublicationFolder does not make a network request.
            Directory.CreateDirectory(settings.CoverImageCacheOriginal);
            string cachedCover = "cached-cover.jpg";
            await File.WriteAllBytesAsync(Path.Combine(settings.CoverImageCacheOriginal, cachedCover), TestImages.Jpeg());
            manga.CoverFileNameInCache = cachedCover;

            context.Series.Add(manga);
            var chapter = new Chapter(manga, "1", null, "Title");
            context.Chapters.Add(chapter);
            var connectorId = new SourceId<Chapter>(chapter, "MockConnector", "site1", "url1", true);
            context.ChapterSourceIds.Add(connectorId);
            await context.SaveChangesAsync();

            var mockConnector = new Mock<SeriesSource>("MockConnector", new[] { "en" }, new[] { "mock.com" }, "icon", settings);
            mockConnector.Setup(c => c.GetChapterImageUrls(It.IsAny<SourceId<Chapter>>()))
                .ReturnsAsync(["http://img/1.jpg"]);

            var sourceStream = new TrackingStream(TestImages.Jpeg());
            mockConnector.Setup(c => c.DownloadImage(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(sourceStream);

            var services = new ServiceCollection();
            services.AddSingleton(context);
            services.AddDbContext<API.Schema.ActionsContext.ActionsContext>(o => o.UseInMemoryDatabase("Actions-" + Guid.NewGuid().ToString("N")));
            services.AddDbContext<API.Schema.NotificationsContext.NotificationsContext>(o => o.UseInMemoryDatabase("Notifications-" + Guid.NewGuid().ToString("N")));
            services.AddSingleton<IClock, SystemClock>();
            services.AddSingleton<IJobStore, InMemoryJobStore>();
            var serviceProvider = services.BuildServiceProvider();


            var dispatcher = new Mock<API.Notifications.Interfaces.INotificationDispatcher>();
            await RunDownload(serviceProvider, settings, mockConnector.Object, connectorId.Key, dispatcher.Object);

            var updated = await context.Chapters.FirstAsync(c => c.Key == chapter.Key);
            Assert.True(updated.Downloaded, "Chapter should be marked downloaded on the happy path.");
            Assert.True(sourceStream.Disposed, "The source image stream returned by DownloadImage must be disposed (no leak).");
            // A successful download emits the "chapter downloaded" notification at the source (replaces the polling observer).
            dispatcher.Verify(d => d.DispatchAsync("Chapter downloaded", It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
        }
        finally
        {
            try { Directory.Delete(tempRoot, recursive: true); } catch { /* best effort */ }
        }
    }

    [Fact]
    public async Task DoWorkInternal_OnFailure_DoesNotMarkAsDownloaded()
    {
        // 1. Setup - Create a real DB but mock the Connector
        var options = new DbContextOptionsBuilder<SeriesContext>()
            .UseInMemoryDatabase(databaseName: "DownloadWorkerFailure")
            .Options;

        using var context = new SeriesContext(options);
        
        var library = new FileLibrary("/tmp/manga", "Test Lib");
        context.FileLibraries.Add(library);
        
        var manga = new Series("Test Series", "Desc", "http://cover.com", SeriesReleaseStatus.Continuing, 
            new List<Author>(), new List<SeriesTag>(), new List<Link>(), new List<AltTitle>(),
            library, 0f, 2024, "en");
        context.Series.Add(manga);
        
        var chapter = new Chapter(manga, "1", null, "Title");
        context.Chapters.Add(chapter);
        
        var connectorId = new SourceId<Chapter>(chapter, "MockConnector", "site1", "url1", true);
        context.ChapterSourceIds.Add(connectorId);
        await context.SaveChangesAsync();

        var settings = new KenkuSettings { AppData = "/tmp", ChapterNamingScheme = "%M - %C" };
        
        var mockConnector = new Mock<SeriesSource>("MockConnector", new[] { "en" }, new[] { "mock.com" }, "icon", settings);
        
        // Simulate a crash during image URL retrieval
        mockConnector.Setup(c => c.GetChapterImageUrls(It.IsAny<SourceId<Chapter>>()))
            .ThrowsAsync(new Exception("Network failure during image retrieval"));

        var services = new ServiceCollection();
        services.AddSingleton(context);
        services.AddDbContext<API.Schema.ActionsContext.ActionsContext>(o => o.UseInMemoryDatabase("Actions"));
        services.AddDbContext<API.Schema.NotificationsContext.NotificationsContext>(o => o.UseInMemoryDatabase("Notifications"));
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IJobStore, InMemoryJobStore>();

        var serviceProvider = services.BuildServiceProvider();

        
        // 2. Act - failures now throw so the dispatcher can record them
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => RunDownload(serviceProvider, settings, mockConnector.Object, connectorId.Key));

        // 3. Assert - The chapter should NOT be marked as downloaded
        var updatedChapter = await context.Chapters.FirstAsync(c => c.Key == chapter.Key);
        Assert.False(updatedChapter.Downloaded, "Chapter should NOT be marked as downloaded after a failure.");
    }

    [Fact]
    public async Task DoWorkInternal_VolumeFolderLayout_WritesChapterIntoVolumeSubfolder()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), "kenku-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        try
        {
            var settings = new KenkuSettings { AppData = tempRoot, ImageCompression = 100 }; // 100 => no re-encode
            var libraryPath = Path.Combine(tempRoot, "library");
            Directory.CreateDirectory(libraryPath);

            var options = new DbContextOptionsBuilder<SeriesContext>()
                .UseInMemoryDatabase("DownloadWorkerLayout-" + Guid.NewGuid().ToString("N"))
                .Options;
            using var context = new SeriesContext(options);

            var library = new FileLibrary(libraryPath, "Test Lib");
            context.FileLibraries.Add(library);
            var manga = new Series("Test Series", "Desc", "http://cover.com/c.jpg", SeriesReleaseStatus.Continuing,
                new List<Author>(), new List<SeriesTag>(), new List<Link>(), new List<AltTitle>(),
                library, 0f, 2024, "en");
            manga.LibraryLayout = LibraryLayout.VolumeFolder;
            context.Series.Add(manga);

            var chapter = new Chapter(manga, "1", 5, "Title");
            context.Chapters.Add(chapter);
            var connectorId = new SourceId<Chapter>(chapter, "MockConnector", "site1", "url1", true);
            context.ChapterSourceIds.Add(connectorId);
            await context.SaveChangesAsync();

            var mockConnector = new Mock<SeriesSource>("MockConnector", new[] { "en" }, new[] { "mock.com" }, "icon", settings);
            mockConnector.Setup(c => c.GetChapterImageUrls(It.IsAny<SourceId<Chapter>>()))
                .ReturnsAsync(["http://img/1.jpg"]);
            mockConnector.Setup(c => c.DownloadImage(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(() => new MemoryStream(TestImages.Jpeg()));

            var services = new ServiceCollection();
            services.AddSingleton(context);
            services.AddDbContext<API.Schema.ActionsContext.ActionsContext>(o => o.UseInMemoryDatabase("Actions-" + Guid.NewGuid().ToString("N")));
            services.AddDbContext<API.Schema.NotificationsContext.NotificationsContext>(o => o.UseInMemoryDatabase("Notifications-" + Guid.NewGuid().ToString("N")));
            services.AddSingleton<IClock, SystemClock>();
            services.AddSingleton<IJobStore, InMemoryJobStore>();
            var serviceProvider = services.BuildServiceProvider();

            await RunDownload(serviceProvider, settings, mockConnector.Object, connectorId.Key);

            string expectedFile = chapter.GetArchiveFileName(settings.ChapterNamingScheme);
            string expectedRelative = Path.Join("Vol 5", expectedFile);
            string expectedFullPath = Path.Combine(libraryPath, manga.DirectoryName, "Vol 5", expectedFile);

            var updated = await context.Chapters.FirstAsync(c => c.Key == chapter.Key);
            Assert.True(updated.Downloaded, "Chapter should be marked downloaded.");
            Assert.Equal(expectedRelative, updated.FileName);
            Assert.True(File.Exists(expectedFullPath), $"Expected chapter archive at {expectedFullPath}");
        }
        finally
        {
            try { Directory.Delete(tempRoot, recursive: true); } catch { /* best effort */ }
        }
    }

    [Fact]
    public async Task DoWorkInternal_VolumeCBZ_WhenClosedVolumeCompletes_QueuesBundleWorker()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), "kenku-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        try
        {
            var settings = new KenkuSettings { AppData = tempRoot, ImageCompression = 100 };
            var libraryPath = Path.Combine(tempRoot, "library");
            Directory.CreateDirectory(libraryPath);

            var options = new DbContextOptionsBuilder<SeriesContext>()
                .UseInMemoryDatabase("DownloadWorkerBundle-" + Guid.NewGuid().ToString("N"))
                .Options;
            using var context = new SeriesContext(options);

            var library = new FileLibrary(libraryPath, "Test Lib");
            context.FileLibraries.Add(library);
            var manga = new Series("Test Series", "Desc", "http://cover.com/c.jpg", SeriesReleaseStatus.Continuing,
                new List<Author>(), new List<SeriesTag>(), new List<Link>(), new List<AltTitle>(),
                library, 0f, 2024, "en");
            manga.LibraryLayout = LibraryLayout.VolumeCBZ;
            context.Series.Add(manga);

            // Volume 1: one chapter already downloaded, the other is the one we download now.
            var ch1 = new Chapter(manga, "1", 1, null) { Downloaded = true, FileName = "Vol 1/ch1.cbz" };
            var ch2 = new Chapter(manga, "2", 1, null);
            // Volume 2 exists (not downloaded) → volume 1 is "closed".
            var ch3 = new Chapter(manga, "3", 2, null);
            context.Chapters.AddRange(ch1, ch2, ch3);
            var connectorId = new SourceId<Chapter>(ch2, "MockConnector", "site2", "url2", true);
            context.ChapterSourceIds.Add(connectorId);
            await context.SaveChangesAsync();

            var mockConnector = new Mock<SeriesSource>("MockConnector", new[] { "en" }, new[] { "mock.com" }, "icon", settings);
            mockConnector.Setup(c => c.GetChapterImageUrls(It.IsAny<SourceId<Chapter>>()))
                .ReturnsAsync(["http://img/1.jpg"]);
            mockConnector.Setup(c => c.DownloadImage(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(() => new MemoryStream(TestImages.Jpeg()));

            var services = new ServiceCollection();
            services.AddSingleton(context);
            services.AddDbContext<API.Schema.ActionsContext.ActionsContext>(o => o.UseInMemoryDatabase("Actions-" + Guid.NewGuid().ToString("N")));
            services.AddDbContext<API.Schema.NotificationsContext.NotificationsContext>(o => o.UseInMemoryDatabase("Notifications-" + Guid.NewGuid().ToString("N")));
            services.AddSingleton<IClock, SystemClock>();
            services.AddSingleton<IJobStore, InMemoryJobStore>();
            var serviceProvider = services.BuildServiceProvider();

            await RunDownload(serviceProvider, settings, mockConnector.Object, connectorId.Key);

            var jobs = await serviceProvider.GetRequiredService<IJobStore>().GetAllAsync();
            var bundleJob = jobs.SingleOrDefault(j => j.Type == ReconcileVolumeBundleHandler.Type);
            Assert.NotNull(bundleJob);
            var payload = JsonSerializer.Deserialize<ReconcileVolumeBundlePayload>(bundleJob!.Payload)!;
            Assert.Equal(manga.Key, payload.SeriesKey);
            Assert.Equal(1, payload.Volume);
        }
        finally
        {
            try { Directory.Delete(tempRoot, recursive: true); } catch { /* best effort */ }
        }
    }

    // Regression for the production "Failed to finalise … ArgumentNullException (source)" bug: the
    // worker's query must eager-load Series.SourceIds. Seeding and running in SEPARATE contexts forces
    // navigations to come from the query's Includes (not in-memory references), so a missing Include
    // surfaces as a null navigation here exactly as it does under Postgres.
    [Fact]
    public async Task DoWorkInternal_LoadsSeriesSourceIds_WritesCoverAndReachesBundleStep()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), "kenku-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        try
        {
            var settings = new KenkuSettings { AppData = tempRoot, ImageCompression = 100 };
            var libraryPath = Path.Combine(tempRoot, "library");
            Directory.CreateDirectory(libraryPath);
            Directory.CreateDirectory(settings.CoverImageCacheOriginal);
            await File.WriteAllBytesAsync(Path.Combine(settings.CoverImageCacheOriginal, "cover.jpg"), TestImages.Jpeg());

            var options = new DbContextOptionsBuilder<SeriesContext>()
                .UseInMemoryDatabase("DownloadWorkerInclude-" + Guid.NewGuid().ToString("N"))
                .Options;

            SourceId<Chapter> connectorId;
            string mangaDir;
            using (var seedCtx = new SeriesContext(options))
            {
                var library = new FileLibrary(libraryPath, "Test Lib");
                seedCtx.FileLibraries.Add(library);
                var manga = new Series("Test Series", "Desc", "http://cover.com/c.jpg", SeriesReleaseStatus.Continuing,
                    new List<Author>(), new List<SeriesTag>(), new List<Link>(), new List<AltTitle>(),
                    library, 0f, 2024, "en");
                manga.LibraryLayout = LibraryLayout.VolumeCBZ;
                manga.CoverFileNameInCache = "cover.jpg";
                seedCtx.Series.Add(manga);
                seedCtx.Set<SourceId<Series>>().Add(new SourceId<Series>(manga, "MockConnector", "series1", "https://x/series1", true));

                var ch1 = new Chapter(manga, "1", 1, null) { Downloaded = true, FileName = "Vol 1/ch1.cbz" };
                var ch2 = new Chapter(manga, "2", 1, null);
                var ch3 = new Chapter(manga, "3", 2, null); // vol 2 exists → vol 1 is closed
                seedCtx.Chapters.AddRange(ch1, ch2, ch3);
                connectorId = new SourceId<Chapter>(ch2, "MockConnector", "site2", "url2", true);
                seedCtx.ChapterSourceIds.Add(connectorId);
                await seedCtx.SaveChangesAsync();
                mangaDir = manga.FullDirectoryPath;
            }

            var mockConnector = new Mock<SeriesSource>("MockConnector", new[] { "en" }, new[] { "mock.com" }, "icon", settings);
            mockConnector.Setup(c => c.GetChapterImageUrls(It.IsAny<SourceId<Chapter>>()))
                .ReturnsAsync(["http://img/1.jpg"]);
            mockConnector.Setup(c => c.DownloadImage(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(() => new MemoryStream(TestImages.Jpeg()));

            using var runCtx = new SeriesContext(options);
            var services = new ServiceCollection();
            services.AddSingleton(runCtx);
            services.AddDbContext<API.Schema.ActionsContext.ActionsContext>(o => o.UseInMemoryDatabase("Actions-" + Guid.NewGuid().ToString("N")));
            services.AddDbContext<API.Schema.NotificationsContext.NotificationsContext>(o => o.UseInMemoryDatabase("Notifications-" + Guid.NewGuid().ToString("N")));
            services.AddSingleton<IClock, SystemClock>();
            services.AddSingleton<IJobStore, InMemoryJobStore>();
            var serviceProvider = services.BuildServiceProvider();

            await RunDownload(serviceProvider, settings, mockConnector.Object, connectorId.Key);

            // Both require the SourceIds-dependent cover step to run without throwing. VolumeCBZ places
            // chapters (and the cover) flat at the series root — they're merged into the bundle.
            Assert.True(File.Exists(Path.Combine(mangaDir, "cover.jpg")), "cover.jpg should be written into the series folder");
            var jobs = await serviceProvider.GetRequiredService<IJobStore>().GetAllAsync();
            Assert.Contains(jobs, j => j.Type == ReconcileVolumeBundleHandler.Type
                && JsonSerializer.Deserialize<ReconcileVolumeBundlePayload>(j.Payload)!.Volume == 1);
        }
        finally
        {
            try { Directory.Delete(tempRoot, recursive: true); } catch { /* best effort */ }
        }
    }

    private sealed class StubAcquirer(AcquireResult result) : IChapterAcquirer
    {
        public string? SeenPinnedUrl;
        public AcquisitionKind Kind => AcquisitionKind.ImageList;
        public Task<AcquireResult> AcquireAsync(SourceId<Chapter> c, SeriesSource s, string p, CancellationToken ct, string? pinnedArchiveUrl = null)
        {
            SeenPinnedUrl = pinnedArchiveUrl;
            return Task.FromResult(result);
        }
    }

    private static (ServiceProvider provider, SeriesContext context, SourceId<Chapter> connectorId, Mock<SeriesSource> connector, KenkuSettings settings)
        BuildAcquirerFixture(AcquireResult result, string dbName)
    {
        var options = new DbContextOptionsBuilder<SeriesContext>().UseInMemoryDatabase(dbName).Options;
        var context = new SeriesContext(options);
        var library = new FileLibrary("/tmp/manga", "Test Lib");
        context.FileLibraries.Add(library);
        var manga = new Series("Test Series", "Desc", "http://cover.com", SeriesReleaseStatus.Continuing,
            new List<Author>(), new List<SeriesTag>(), new List<Link>(), new List<AltTitle>(),
            library, 0f, 2024, "en");
        context.Series.Add(manga);
        var chapter = new Chapter(manga, "1", null, "Title");
        context.Chapters.Add(chapter);
        var connectorId = new SourceId<Chapter>(chapter, "MockConnector", "site1", "url1", true);
        context.ChapterSourceIds.Add(connectorId);
        context.SaveChanges();

        var settings = new KenkuSettings { AppData = "/tmp", ChapterNamingScheme = "%M - %C" };
        var connector = new Mock<SeriesSource>("MockConnector", new[] { "en" }, new[] { "mock.com" }, "icon", settings);

        var services = new ServiceCollection();
        services.AddSingleton(context);
        services.AddDbContext<API.Schema.ActionsContext.ActionsContext>(o => o.UseInMemoryDatabase("Actions-" + dbName));
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IJobStore, InMemoryJobStore>();
        return (services.BuildServiceProvider(), context, connectorId, connector, settings);
    }

    [Fact]
    public async Task DownloadAsync_FailsClearly_WhenNoAcquirerHandlesTheSourcesKind()
    {
        var (provider, context, connectorId, connector, settings) =
            BuildAcquirerFixture(new AcquireResult.Deferred(), "DownloadNoAcquirer");
        using var scope = provider.CreateScope();
        var p = scope.ServiceProvider;
        var service = new ChapterDownloadService(settings, [connector.Object], p.GetRequiredService<IJobStore>(),
            p.GetRequiredService<IClock>(), [], new LibraryLayoutResolver());

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => service.DownloadAsync(context,
            p.GetRequiredService<API.Schema.ActionsContext.ActionsContext>(), connectorId.Key, CancellationToken.None));

        Assert.Contains(nameof(AcquisitionKind.ImageList), error.Message);
    }

    [Fact]
    public async Task DownloadAsync_DeferredAcquisition_ReturnsFalse_WithoutMarkingDownloadedOrThrowing()
    {
        var (provider, context, connectorId, connector, settings) =
            BuildAcquirerFixture(new AcquireResult.Deferred(), "DownloadDeferred");
        using var scope = provider.CreateScope();
        var p = scope.ServiceProvider;
        var service = new ChapterDownloadService(settings, [connector.Object], p.GetRequiredService<IJobStore>(),
            p.GetRequiredService<IClock>(), [new StubAcquirer(new AcquireResult.Deferred())], new LibraryLayoutResolver());

        DownloadOutcome outcome = await service.DownloadAsync(context,
            p.GetRequiredService<API.Schema.ActionsContext.ActionsContext>(), connectorId.Key, CancellationToken.None);

        Assert.Equal(DownloadOutcome.Deferred, outcome);
        var chapter = await context.Chapters.FirstAsync(c => c.Key == connectorId.ObjId);
        Assert.False(chapter.Downloaded, "a deferred acquisition must not mark the chapter Downloaded");
    }

    [Fact]
    public async Task DownloadAsync_IncompleteAcquisition_MarksDownloaded_AndRecordsTheMissingPageCount()
    {
        var (provider, context, connectorId, connector, settings) =
            BuildAcquirerFixture(new AcquireResult.Acquired("/tmp/ch.cbz", MissingPages: 2), "DownloadIncomplete");
        using var scope = provider.CreateScope();
        var p = scope.ServiceProvider;
        var service = new ChapterDownloadService(settings, [connector.Object], p.GetRequiredService<IJobStore>(),
            p.GetRequiredService<IClock>(), [new StubAcquirer(new AcquireResult.Acquired("/tmp/ch.cbz", MissingPages: 2))], new LibraryLayoutResolver());

        DownloadOutcome outcome = await service.DownloadAsync(context,
            p.GetRequiredService<API.Schema.ActionsContext.ActionsContext>(), connectorId.Key, CancellationToken.None);

        Assert.Equal(DownloadOutcome.Downloaded, outcome);
        var chapter = await context.Chapters.FirstAsync(c => c.Key == connectorId.ObjId);
        Assert.True(chapter.Downloaded, "an incomplete-but-saved chapter is still Downloaded");
        Assert.Equal(2, chapter.MissingPageCount);
    }

    [Fact]
    public async Task DownloadAsync_AlreadyOnDisk_IsNoOpUnlessForced()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), "kenku-force-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        try
        {
            var settings = new KenkuSettings { AppData = tempRoot, ChapterNamingScheme = "%M - %C" };
            var libraryPath = Path.Combine(tempRoot, "library");
            Directory.CreateDirectory(libraryPath);
            var options = new DbContextOptionsBuilder<SeriesContext>().UseInMemoryDatabase("Force-" + Guid.NewGuid().ToString("N")).Options;
            using var context = new SeriesContext(options);
            var library = new FileLibrary(libraryPath, "Test Lib");
            context.FileLibraries.Add(library);
            var manga = new Series("Test Series", "Desc", "http://c", SeriesReleaseStatus.Continuing,
                new List<Author>(), new List<SeriesTag>(), new List<Link>(), new List<AltTitle>(), library, 0f, 2024, "en");
            context.Series.Add(manga);
            var chapter = new Chapter(manga, "1", null, "Title");
            context.Chapters.Add(chapter);
            var connectorId = new SourceId<Chapter>(chapter, "MockConnector", "site1", "url1", true);
            context.ChapterSourceIds.Add(connectorId);
            await context.SaveChangesAsync();

            // Put the chapter's .cbz on disk so CheckDownloaded reports it as present.
            string onDisk = chapter.GetFullFilepath(settings.ChapterNamingScheme)!;
            Directory.CreateDirectory(Path.GetDirectoryName(onDisk)!);
            await File.WriteAllTextAsync(onDisk, "stale");

            var connector = new Mock<SeriesSource>("MockConnector", new[] { "en" }, new[] { "mock.com" }, "icon", settings);
            var services = new ServiceCollection();
            services.AddSingleton(context);
            services.AddDbContext<API.Schema.ActionsContext.ActionsContext>(o => o.UseInMemoryDatabase("Actions-" + Guid.NewGuid().ToString("N")));
            services.AddSingleton<IClock, SystemClock>();
            services.AddSingleton<IJobStore, InMemoryJobStore>();
            var p = services.BuildServiceProvider();
            var actions = p.GetRequiredService<API.Schema.ActionsContext.ActionsContext>();
            ChapterDownloadService Service() => new(settings, [connector.Object], p.GetRequiredService<IJobStore>(),
                p.GetRequiredService<IClock>(), [new StubAcquirer(new AcquireResult.Acquired(onDisk))], new LibraryLayoutResolver());

            Assert.Equal(DownloadOutcome.AlreadyDownloaded,
                await Service().DownloadAsync(context, actions, connectorId.Key, CancellationToken.None));

            Assert.Equal(DownloadOutcome.Downloaded,
                await Service().DownloadAsync(context, actions, connectorId.Key, CancellationToken.None, force: true));
        }
        finally
        {
            try { Directory.Delete(tempRoot, recursive: true); } catch { /* best effort */ }
        }
    }

    [Fact]
    public async Task DownloadAsync_FailedAcquisition_ThrowsWithTheAcquirersReason()
    {
        var (provider, context, connectorId, connector, settings) =
            BuildAcquirerFixture(new AcquireResult.Failed("no seeders to be found"), "DownloadFailedReason");
        using var scope = provider.CreateScope();
        var p = scope.ServiceProvider;
        var service = new ChapterDownloadService(settings, [connector.Object], p.GetRequiredService<IJobStore>(),
            p.GetRequiredService<IClock>(), [new StubAcquirer(new AcquireResult.Failed("no seeders to be found"))], new LibraryLayoutResolver());

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => service.DownloadAsync(context,
            p.GetRequiredService<API.Schema.ActionsContext.ActionsContext>(), connectorId.Key, CancellationToken.None));

        Assert.Contains("no seeders to be found", ex.Message);
    }

    [Fact]
    public async Task DownloadAsync_PassesThePinnedUrlToTheAcquirer()
    {
        var (provider, context, connectorId, connector, settings) =
            BuildAcquirerFixture(new AcquireResult.Deferred(), "DownloadPinned");
        using var scope = provider.CreateScope();
        var p = scope.ServiceProvider;
        var stub = new StubAcquirer(new AcquireResult.Deferred());
        var service = new ChapterDownloadService(settings, [connector.Object], p.GetRequiredService<IJobStore>(),
            p.GetRequiredService<IClock>(), [stub], new LibraryLayoutResolver());

        await service.DownloadAsync(context,
            p.GetRequiredService<API.Schema.ActionsContext.ActionsContext>(), connectorId.Key, CancellationToken.None,
            pinnedArchiveUrl: "https://getcomics.org/dls/series");

        Assert.Equal("https://getcomics.org/dls/series", stub.SeenPinnedUrl);
    }
}
