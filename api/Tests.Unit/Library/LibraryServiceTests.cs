using API.Schema.ActionsContext;
using API.Schema.ActionsContext.Actions;
using API.Schema.SeriesContext;
using API;
using API.Library;
using API.Library.Layout;
using API.Jobs;
using Microsoft.EntityFrameworkCore;
using Xunit;
using SchemaSeries = API.Schema.SeriesContext.Series;
using SchemaChapter = API.Schema.SeriesContext.Chapter;
using SchemaFileLibrary = API.Schema.SeriesContext.FileLibrary;

namespace API.Tests.Unit.Library;

public class LibraryServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"DataMoveTest_{Guid.NewGuid()}");
    private readonly ActionsContext _context;

    public LibraryServiceTests()
    {
        Directory.CreateDirectory(_root);
        _context = new ActionsContext(new DbContextOptionsBuilder<ActionsContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    }

    public void Dispose()
    {
        _context.Dispose();
        try { Directory.Delete(_root, recursive: true); } catch { /* best effort */ }
    }

    private Task Move(string from, string to) =>
        new LibraryService(new KenkuSettings(), new InMemoryJobStore(), new FakeClock()).MoveAsync(_context, from, to, CancellationToken.None);

    [Fact]
    public async Task Move_WhenSourceIsFile_MovesFileSuccessfully()
    {
        var source = Path.Combine(_root, "old_file.txt");
        var dest = Path.Combine(_root, "new_file.txt");
        await File.WriteAllTextAsync(source, "content");

        await Move(source, dest);

        Assert.False(File.Exists(source));
        Assert.True(File.Exists(dest));
        Assert.Equal("content", await File.ReadAllTextAsync(dest));
    }

    [Fact]
    public async Task Move_WhenSourceIsDirectory_MovesDirectorySuccessfully()
    {
        var source = Path.Combine(_root, "SourceFolder");
        var dest = Path.Combine(_root, "DestFolder");
        Directory.CreateDirectory(source);
        await File.WriteAllTextAsync(Path.Combine(source, "data.txt"), "hello");

        await Move(source, dest);

        Assert.False(Directory.Exists(source));
        Assert.True(File.Exists(Path.Combine(dest, "data.txt")));
    }

    [Fact]
    public async Task Move_WhenTargetDirectoryDoesNotExist_CreatesDirectoryAndMovesFile()
    {
        var source = Path.Combine(_root, "source.txt");
        var dest = Path.Combine(_root, "deep", "path", "target.txt");
        await File.WriteAllTextAsync(source, "data");

        await Move(source, dest);

        Assert.True(File.Exists(dest));
    }

    [Fact]
    public async Task Move_WhenDestinationExists_DoesNotMoveOrRecord()
    {
        var source = Path.Combine(_root, "source.txt");
        var dest = Path.Combine(_root, "dest.txt");
        await File.WriteAllTextAsync(source, "source");
        await File.WriteAllTextAsync(dest, "already exists");

        await Move(source, dest);

        Assert.True(File.Exists(source));
        Assert.Equal("already exists", await File.ReadAllTextAsync(dest));
        Assert.Empty(_context.Actions);
    }

    [Fact]
    public async Task Move_WhenSourceMissing_DoesNotRecord()
    {
        await Move(Path.Combine(_root, "ghost.txt"), Path.Combine(_root, "dest.txt"));
        Assert.Empty(_context.Actions);
    }

    [Fact]
    public async Task Move_RecordsDataMovedActionWithFromAndTo()
    {
        var source = Path.Combine(_root, "a.txt");
        var dest = Path.Combine(_root, "sub", "b.txt");
        await File.WriteAllTextAsync(source, "x");

        await Move(source, dest);

        var record = Assert.IsType<DataMovedActionRecord>(Assert.Single(_context.Actions));
        Assert.Equal(source, record.From);
        Assert.Equal(dest, record.To);
    }

    private static SeriesContext NewSeriesContext() =>
        new(new DbContextOptionsBuilder<SeriesContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private LibraryService Service(InMemoryJobStore? store = null) =>
        new(new KenkuSettings { AppData = _root }, store ?? new InMemoryJobStore(), new FakeClock());

    private async Task<(SchemaSeries series, SchemaChapter[] chapters)> SeedSeries(
        SeriesContext ctx, int[] volumes, Func<SchemaChapter, string> fileName,
        LibraryLayout layout = LibraryLayout.Flat)
    {
        string libraryPath = Path.Combine(_root, "lib");
        Directory.CreateDirectory(libraryPath);
        var library = new SchemaFileLibrary(libraryPath, "Library");
        ctx.FileLibraries.Add(library);
        var series = new SchemaSeries("Dragon Ball Z", "", "", SeriesReleaseStatus.Continuing, [], [], [], [], library)
        {
            LibraryLayout = layout
        };
        ctx.Series.Add(series);
        SchemaChapter[] chapters = volumes
            .Select((volume, i) => new SchemaChapter(series, (i + 1).ToString(), volume))
            .ToArray();
        foreach (SchemaChapter chapter in chapters)
            chapter.FileName = fileName(chapter);
        ctx.Chapters.AddRange(chapters);
        await ctx.SaveChangesAsync();
        return (series, chapters);
    }

    [Fact]
    public async Task GetReorganizePreview_ForAnUnknownSeries_ReturnsNull()
    {
        using SeriesContext ctx = NewSeriesContext();

        Assert.Null(await Service().GetReorganizePreviewAsync(ctx, "nope", CancellationToken.None));
    }

    [Fact]
    public async Task Reorganize_ForAnUnknownSeries_ReturnsNull()
    {
        using SeriesContext ctx = NewSeriesContext();

        Assert.Null(await Service().ReorganizeAsync(ctx, "nope", CancellationToken.None));
    }

    [Fact]
    public async Task ChangeLayout_ForAnUnknownSeries_ReturnsNull()
    {
        using SeriesContext ctx = NewSeriesContext();

        Assert.Null(await Service().ChangeLayoutAsync(ctx, "nope", LibraryLayout.VolumeFolder, CancellationToken.None));
    }

    [Fact]
    public async Task Reorganize_WhenEveryFileIsInPlace_ReturnsAnEmptyJobIdAndEnqueuesNothing()
    {
        using SeriesContext ctx = NewSeriesContext();
        var settings = new KenkuSettings { AppData = _root };
        var (series, _) = await SeedSeries(ctx, [1, 1], c => c.GetArchiveFileName(settings.ChapterNamingScheme));
        var store = new InMemoryJobStore();

        var result = await Service(store).ReorganizeAsync(ctx, series.Key, CancellationToken.None);

        Assert.Equal(string.Empty, result!.JobId);
        Assert.Empty(await store.GetAllAsync());
    }

    [Fact]
    public async Task Reorganize_EnqueuesOnePlacementJobPerMisplacedFile_KeyedOnTheSeriesAndTheChapter()
    {
        using SeriesContext ctx = NewSeriesContext();
        var settings = new KenkuSettings { AppData = _root };
        var (series, chapters) = await SeedSeries(ctx, [1, 1], c => $"wrong-{c.ChapterNumber}.cbz");
        var store = new InMemoryJobStore();

        var result = await Service(store).ReorganizeAsync(ctx, series.Key, CancellationToken.None);

        var jobs = await store.GetAllAsync();
        Assert.Equal(2, jobs.Count);
        Assert.Contains(result!.JobId, jobs.Select(j => j.Key));
        foreach (SchemaChapter chapter in chapters)
        {
            var job = Assert.Single(jobs, j => j.DedupKey == ChapterFilePlacementReconciler.DedupKey(chapter.Key));
            Assert.Equal(PlaceChapterFileHandler.Type, job.Type);
            Assert.Equal(series.Key, job.ResourceKey);
            Assert.Equal(
                PlaceChapterFileHandler.PayloadFor(chapter.Key, chapter.GetArchiveFileName(settings.ChapterNamingScheme)),
                job.Payload);
        }
    }

    [Fact]
    public async Task ChangeLayout_StoresTheLayoutAndPreviewsTheMovesWithoutEnqueuingAny()
    {
        using SeriesContext ctx = NewSeriesContext();
        var (series, _) = await SeedSeries(ctx, [3], c => "wrong.cbz");
        var store = new InMemoryJobStore();

        var result = await Service(store).ChangeLayoutAsync(ctx, series.Key, LibraryLayout.VolumeFolder, CancellationToken.None);

        Assert.Equal("VolumeFolder", result!.Layout);
        Assert.Contains("Vol 3", Assert.Single(result.ReorganizePreview.Moves).To);
        Assert.Equal(LibraryLayout.VolumeFolder, (await ctx.Series.SingleAsync()).LibraryLayout);
        Assert.Empty(await store.GetAllAsync());
    }
}
