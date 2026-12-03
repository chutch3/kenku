using API.Jobs;
using API.Platform;
using API.Schema.SeriesContext;
using API.Sources;
using API.Volumes;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;
using API.Volumes.Matching;
using API;
using API.Sources.Manga;
using API.Sources.Wikipedia;
using API.Sources.AniList;
using SchemaChapter = API.Schema.SeriesContext.Chapter;
using SchemaFileLibrary = API.Schema.SeriesContext.FileLibrary;
using SchemaSeries = API.Schema.SeriesContext.Series;

namespace API.Tests.Unit.Volumes;

/// <summary>
/// The volume operations behind the controllers: listing, manual assignment, bundle requests and the
/// unresolved dashboard. Each returns an outcome the controllers translate to HTTP.
/// </summary>
public class VolumeServiceTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"VolumeServiceTest_{Guid.NewGuid()}");
    private readonly SeriesContext _context = new(new DbContextOptionsBuilder<SeriesContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private readonly InMemoryJobStore _jobs = new();

    public VolumeServiceTests() => Directory.CreateDirectory(_tempDir);

    public void Dispose()
    {
        _context.Dispose();
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, true);
    }

    internal static VolumeService CreateService(KenkuSettings settings, IJobStore jobStore,
        IMangaDex? mangaDex = null, SourceRegistry? sources = null, IWikipediaClient? wikipedia = null)
    {
        mangaDex ??= Mock.Of<IMangaDex>();
        if (wikipedia is null)
        {
            var empty = new Mock<IWikipediaClient>();
            empty.Setup(w => w.GetVolumeMapAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new Dictionary<string, int>());
            wikipedia = empty.Object;
        }
        return new VolumeService(settings, jobStore, new SystemClock(), new VolumeBundler(settings),
            new SeriesMatcher(mangaDex, Mock.Of<IAniListClient>()),
            new ExactVolumeSources(mangaDex, wikipedia),
            new ColorVolumeHeuristic(new ArchiveCoverColorDetector()), sources);
    }

    private VolumeService Service() => CreateService(new KenkuSettings { AppData = _tempDir }, _jobs);

    private SchemaFileLibrary? _library;

    private async Task<SchemaSeries> SeedSeries(string name = "Berserk")
    {
        if (_library is null)
        {
            string libraryPath = Path.Combine(_tempDir, "lib");
            Directory.CreateDirectory(libraryPath);
            _library = new SchemaFileLibrary(libraryPath, "Library");
            _context.FileLibraries.Add(_library);
        }

        var series = new SchemaSeries(name, "", "", SeriesReleaseStatus.Continuing, [], [], [], [], _library);
        _context.Series.Add(series);
        await _context.SaveChangesAsync();
        return series;
    }

    private async Task<SchemaChapter> SeedChapter(SchemaSeries series, string number, int? volume,
        string? fileName = null, bool downloaded = false, bool bundled = false)
    {
        var chapter = new SchemaChapter(series, number, volume) { FileName = fileName, Downloaded = downloaded, IsBundled = bundled };
        _context.Chapters.Add(chapter);
        await _context.SaveChangesAsync();
        return chapter;
    }

    [Fact]
    public async Task GetVolumes_ForAnUnknownSeries_ReturnsNull()
    {
        Assert.Null(await Service().GetVolumesAsync(_context, "nope", CancellationToken.None));
    }

    [Fact]
    public async Task GetVolumes_GroupsChaptersByVolume_AndListsUnassignedChaptersSeparately()
    {
        SchemaSeries series = await SeedSeries();
        await SeedChapter(series, "1", 1);
        await SeedChapter(series, "2", 1);
        await SeedChapter(series, "3", 2);
        await SeedChapter(series, "4", null);

        var result = await Service().GetVolumesAsync(_context, series.Key, CancellationToken.None);

        Assert.Equal([1, 2], result!.Volumes.Select(v => v.VolumeNumber));
        Assert.Equal([2, 1], result.Volumes.Select(v => v.ChapterCount));
        Assert.Equal(["4"], result.Unassigned.Select(c => c.ChapterNumber));
    }

    [Fact]
    public async Task AssignVolumes_ForAnUnknownSeries_ReturnsNull()
    {
        Assert.Null(await Service().AssignVolumesAsync(_context, "nope", new Dictionary<string, int> { ["1"] = 1 }, CancellationToken.None));
    }

    [Fact]
    public async Task AssignVolumes_SetsTheVolumeWithManualConfidence_AndMarksTheMetadataSourceManualAndConfirmed()
    {
        SchemaSeries series = await SeedSeries();
        SchemaChapter chapter = await SeedChapter(series, "1", null);

        var result = await Service().AssignVolumesAsync(_context, series.Key, new Dictionary<string, int> { ["1"] = 3 }, CancellationToken.None);

        Assert.Equal(1, result!.Applied);
        Assert.Empty(result.NotFound);
        SchemaChapter saved = await _context.Chapters.SingleAsync(c => c.Key == chapter.Key);
        Assert.Equal(3, saved.VolumeNumber);
        Assert.Equal(MetadataConfidence.Manual, saved.MetadataConfidence);
        MetadataSource source = (await _context.Series.Include(s => s.MetadataSource).SingleAsync()).MetadataSource!;
        Assert.Equal(MetadataSourceType.Manual, source.SourceType);
        Assert.Equal(MetadataSourceStatus.Confirmed, source.Status);
    }

    [Fact]
    public async Task AssignVolumes_ReportsChapterNumbersItCannotFind_AndMatchesNumbersIgnoringCase()
    {
        SchemaSeries series = await SeedSeries();
        await SeedChapter(series, "1", null);

        var result = await Service().AssignVolumesAsync(_context, series.Key,
            new Dictionary<string, int> { ["1"] = 1, ["99"] = 2 }, CancellationToken.None);

        Assert.Equal(1, result!.Applied);
        Assert.Equal(["99"], result.NotFound);
    }

    [Fact]
    public async Task AssignChapterVolume_ForAnUnknownChapter_ReturnsNeitherAResultNorAnError()
    {
        var (result, error) = await Service().AssignChapterVolumeAsync(_context, "nope", 1, CancellationToken.None);

        Assert.Null(result);
        Assert.Null(error);
    }

    [Fact]
    public async Task AssignChapterVolume_WithAVolume_SetsItWithManualConfidence()
    {
        SchemaSeries series = await SeedSeries();
        SchemaChapter chapter = await SeedChapter(series, "1", null);

        var (result, error) = await Service().AssignChapterVolumeAsync(_context, chapter.Key, 4, CancellationToken.None);

        Assert.Null(error);
        Assert.Equal(4, result!.VolumeNumber);
        Assert.Equal("Manual", result.MetadataConfidence);
        Assert.Equal(MetadataConfidence.Manual, (await _context.Chapters.SingleAsync()).MetadataConfidence);
    }

    [Fact]
    public async Task AssignChapterVolume_WithNoVolume_ClearsTheVolumeAndItsConfidence()
    {
        SchemaSeries series = await SeedSeries();
        SchemaChapter chapter = await SeedChapter(series, "1", 2);
        chapter.MetadataConfidence = MetadataConfidence.Manual;
        await _context.SaveChangesAsync();

        var (result, _) = await Service().AssignChapterVolumeAsync(_context, chapter.Key, null, CancellationToken.None);

        Assert.Null(result!.VolumeNumber);
        Assert.Null(result.MetadataConfidence);
        SchemaChapter saved = await _context.Chapters.SingleAsync();
        Assert.Null(saved.VolumeNumber);
        Assert.Null(saved.MetadataConfidence);
    }

    [Fact]
    public async Task RequestBundle_ForAnUnknownSeries_ReportsSeriesNotFound()
    {
        var outcome = await Service().RequestBundleAsync(_context, "nope", 1, CancellationToken.None);

        Assert.Equal(VolumeJobStatus.SeriesNotFound, outcome.Status);
        Assert.Empty(await _jobs.GetAllAsync());
    }

    [Fact]
    public async Task RequestBundle_WhenNoUnbundledChapterHasAFile_IsAConflictAndEnqueuesNothing()
    {
        SchemaSeries series = await SeedSeries();
        await SeedChapter(series, "1", 1, fileName: null);

        var outcome = await Service().RequestBundleAsync(_context, series.Key, 1, CancellationToken.None);

        Assert.Equal(VolumeJobStatus.Conflict, outcome.Status);
        Assert.Contains("No unbundled chapters", outcome.Message);
        Assert.Empty(await _jobs.GetAllAsync());
    }

    [Fact]
    public async Task RequestBundle_WhenChaptersAreReady_EnqueuesABundleJobKeyedOnTheSeries()
    {
        SchemaSeries series = await SeedSeries();
        await SeedChapter(series, "1", 1, fileName: "c1.cbz");

        var outcome = await Service().RequestBundleAsync(_context, series.Key, 1, CancellationToken.None);

        Assert.Equal(VolumeJobStatus.Accepted, outcome.Status);
        var job = Assert.Single(await _jobs.GetAllAsync());
        Assert.Equal(job.Key, outcome.JobKey);
        Assert.Equal(ReconcileVolumeBundleHandler.Type, job.Type);
        Assert.Equal(series.Key, job.ResourceKey);
        Assert.Equal(ReconcileVolumeBundleHandler.PayloadFor(series.Key, 1, BundleAction.Bundle), job.Payload);
    }

    [Fact]
    public async Task RequestUnbundle_ReportsWhichPartIsMissing_OrConflicts()
    {
        Assert.Equal(VolumeJobStatus.SeriesNotFound,
            (await Service().RequestUnbundleAsync(_context, "nope", 1, CancellationToken.None)).Status);

        SchemaSeries series = await SeedSeries();
        Assert.Equal(VolumeJobStatus.VolumeNotFound,
            (await Service().RequestUnbundleAsync(_context, series.Key, 1, CancellationToken.None)).Status);

        _context.VolumeMetadata.Add(new VolumeMetadata(series, 1));
        await _context.SaveChangesAsync();
        var notBundled = await Service().RequestUnbundleAsync(_context, series.Key, 1, CancellationToken.None);
        Assert.Equal(VolumeJobStatus.Conflict, notBundled.Status);
        Assert.Equal("Volume is not bundled", notBundled.Message);
        Assert.Empty(await _jobs.GetAllAsync());
    }

    [Fact]
    public async Task RequestUnbundle_WarnsWhenThereIsNoChapterMap_AndStaysSilentWhenThereIsOne()
    {
        SchemaSeries series = await SeedSeries();
        var withMap = new VolumeMetadata(series, 1) { ArchiveFileName = "Vol 1.cbz" };
        var withoutMap = new VolumeMetadata(series, 2) { ArchiveFileName = "Vol 2.cbz" };
        _context.VolumeMetadata.AddRange(withMap, withoutMap);
        SchemaChapter chapter = await SeedChapter(series, "1", 1, bundled: true);
        _context.BundleChapterMaps.Add(new BundleChapterMap { VolumeKey = withMap.Key, ChapterKey = chapter.Key, StartPage = 0, PageCount = 10 });
        await _context.SaveChangesAsync();

        var silent = await Service().RequestUnbundleAsync(_context, series.Key, 1, CancellationToken.None);
        var warned = await Service().RequestUnbundleAsync(_context, series.Key, 2, CancellationToken.None);

        Assert.Equal(VolumeJobStatus.Accepted, silent.Status);
        Assert.Null(silent.Message);
        Assert.Equal(VolumeJobStatus.Accepted, warned.Status);
        Assert.Contains("incomplete", warned.Message, StringComparison.OrdinalIgnoreCase);
        var jobs = await _jobs.GetAllAsync();
        Assert.Equal(
            new[]
            {
                ReconcileVolumeBundleHandler.PayloadFor(series.Key, 1, BundleAction.Unbundle),
                ReconcileVolumeBundleHandler.PayloadFor(series.Key, 2, BundleAction.Unbundle)
            }.Order(),
            jobs.Select(j => j.Payload).Order());
    }

    [Fact]
    public async Task GetUnresolved_CountsDownloadedChaptersWithoutAVolumeAndWithoutAFile()
    {
        SchemaSeries series = await SeedSeries("Unresolved");
        await SeedChapter(series, "1", null, fileName: "c1.cbz", downloaded: true);
        await SeedChapter(series, "2", 1, fileName: null, downloaded: true);
        await SeedChapter(series, "3", 1, fileName: "c3.cbz", downloaded: true);
        await SeedChapter(series, "4", null, fileName: null, downloaded: false);
        SchemaSeries fine = await SeedSeries("Fine");
        await SeedChapter(fine, "1", 1, fileName: "f1.cbz", downloaded: true);

        var result = await Service().GetUnresolvedAsync(_context, CancellationToken.None);

        var entry = Assert.Single(result.Series);
        Assert.Equal(series.Key, entry.SeriesId);
        Assert.Equal(1, entry.UnresolvedChapterCount);
        Assert.Equal(1, entry.MissingFileCount);
    }
}
