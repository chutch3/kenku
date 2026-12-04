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
    private readonly SeriesContext _seriesContext;

    public LibraryServiceTests()
    {
        Directory.CreateDirectory(_root);
        _seriesContext = new SeriesContext(new DbContextOptionsBuilder<SeriesContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        _context = new ActionsContext(new DbContextOptionsBuilder<ActionsContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    }

    public void Dispose()
    {
        _context.Dispose();
        _seriesContext.Dispose();
        try { Directory.Delete(_root, recursive: true); } catch { /* best effort */ }
    }

    private static LibraryService OrphanService() => new(new KenkuSettings(), new InMemoryJobStore(), new FakeClock());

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

    [Fact]
    public async Task RemoveOrphanedFiles_RemovesOrphanedCbzFile()
    {
        // Setup library
        var library = new SchemaFileLibrary(_root, "Test Library");
        _seriesContext.FileLibraries.Add(library);
        
        // Setup tracked manga and chapter
        var manga = new SchemaSeries("Tracked Series", "Desc", "http://example.com/cover.jpg", SeriesReleaseStatus.Continuing, [], [], [], [], library);
        _seriesContext.Series.Add(manga);
        
        var chapter = new SchemaChapter(manga, "1", 1) { Downloaded = true, FileName = "tracked.cbz" };
        _seriesContext.Chapters.Add(chapter);
        await _seriesContext.SaveChangesAsync();

        // Create files on disk
        string trackedFile = Path.Combine(_root, manga.DirectoryName, "tracked.cbz");
        Directory.CreateDirectory(Path.GetDirectoryName(trackedFile)!);
        File.WriteAllText(trackedFile, "tracked content");

        string orphanedFile = Path.Combine(_root, "orphaned.cbz");
        File.WriteAllText(orphanedFile, "orphaned content");

        // Run worker
        await OrphanService().RemoveOrphanedFilesAsync(_seriesContext, dryRun: false, force: false, CancellationToken.None);

        Assert.True(File.Exists(trackedFile), "Tracked file should still exist");
        Assert.False(File.Exists(orphanedFile), "Orphaned file should be deleted");
    }

    [Fact]
    public async Task RemoveOrphanedFiles_WhenFileMovedToSubdirectory_RemovesOrphanedOriginalFile()
    {
        // Setup library
        var library = new SchemaFileLibrary(_root, "Test Library");
        _seriesContext.FileLibraries.Add(library);
        
        // Setup tracked manga and chapter pointing to a subdirectory
        var manga = new SchemaSeries("MoveSeries", "Desc", "http://example.com/cover.jpg", SeriesReleaseStatus.Continuing, [], [], [], [], library);
        _seriesContext.Series.Add(manga);
        
        string subDir = "Volume 1";
        string fileName = "chapter1.cbz";
        var chapter = new SchemaChapter(manga, "1", 1) { Downloaded = true, FileName = Path.Combine(subDir, fileName) };
        _seriesContext.Chapters.Add(chapter);
        await _seriesContext.SaveChangesAsync();

        // Create the tracked file in the subdirectory
        string trackedFile = Path.Combine(_root, manga.DirectoryName, subDir, fileName);
        Directory.CreateDirectory(Path.GetDirectoryName(trackedFile)!);
        File.WriteAllText(trackedFile, "new content");

        // Create the orphaned original file in the root manga directory
        string orphanedFile = Path.Combine(_root, manga.DirectoryName, fileName);
        File.WriteAllText(orphanedFile, "old content");

        // Run worker
        await OrphanService().RemoveOrphanedFilesAsync(_seriesContext, dryRun: false, force: false, CancellationToken.None);

        Assert.True(File.Exists(trackedFile), "Tracked file in subdirectory should still exist");
        Assert.False(File.Exists(orphanedFile), "Orphaned original file in root directory should be deleted");
    }

    [Fact]
    public async Task RemoveOrphanedFiles_WhenLibraryHasFilesButNothingTracked_SkipsDeletion()
    {
        // A library full of archives with ZERO tracked chapters is the classic "library path wrong /
        // series not imported / DB reset" case — the worker must refuse to wipe it without force.
        var library = new SchemaFileLibrary(_root, "Untracked Library");
        _seriesContext.FileLibraries.Add(library);
        await _seriesContext.SaveChangesAsync(); // deliberately no chapters tracked

        string a = Path.Combine(_root, "a.cbz");
        string b = Path.Combine(_root, "b.cbz");
        string c = Path.Combine(_root, "c.cbz");
        File.WriteAllText(a, "1");
        File.WriteAllText(b, "2");
        File.WriteAllText(c, "3");

        await OrphanService().RemoveOrphanedFilesAsync(_seriesContext, dryRun: false, force: false, CancellationToken.None);

        Assert.True(File.Exists(a) && File.Exists(b) && File.Exists(c),
            "An untracked library must not be wiped without force.");
    }

    [Fact]
    public async Task RemoveOrphanedFiles_WhenForced_DeletesUntrackedLibraryFiles()
    {
        var library = new SchemaFileLibrary(_root, "Untracked Library");
        _seriesContext.FileLibraries.Add(library);
        await _seriesContext.SaveChangesAsync();

        string orphan = Path.Combine(_root, "a.cbz");
        File.WriteAllText(orphan, "1");

        await OrphanService().RemoveOrphanedFilesAsync(_seriesContext, dryRun: false, force: true, CancellationToken.None);

        Assert.False(File.Exists(orphan), "force=true should override the guard and delete orphans.");
    }

    [Fact]
    public async Task RemoveOrphanedFiles_KeepsVolumeBundle()
    {
        var library = new SchemaFileLibrary(_root, "Test Library");
        _seriesContext.FileLibraries.Add(library);
        var manga = new SchemaSeries("Bundled Series", "Desc", "http://example.com/cover.jpg", SeriesReleaseStatus.Continuing, [], [], [], [], library);
        _seriesContext.Series.Add(manga);
        _seriesContext.VolumeMetadata.Add(new VolumeMetadata(manga, 1) { ArchiveFileName = "Vol 1.cbz" });
        await _seriesContext.SaveChangesAsync();

        string bundle = Path.Combine(_root, manga.DirectoryName, "Vol 1.cbz");
        Directory.CreateDirectory(Path.GetDirectoryName(bundle)!);
        File.WriteAllText(bundle, "bundle content");
        string orphan = Path.Combine(_root, manga.DirectoryName, "orphaned.cbz");
        File.WriteAllText(orphan, "orphaned content");

        await OrphanService().RemoveOrphanedFilesAsync(_seriesContext, dryRun: false, force: true, CancellationToken.None);

        Assert.True(File.Exists(bundle));
        Assert.False(File.Exists(orphan));
    }

    private async Task<List<string>> SeedTrackedArchives(int count)
    {
        var library = new SchemaFileLibrary(_root, "Test Library");
        _seriesContext.FileLibraries.Add(library);
        var series = new SchemaSeries("Tracked Series", "Desc", "http://example.com/cover.jpg", SeriesReleaseStatus.Continuing, [], [], [], [], library);
        _seriesContext.Series.Add(series);
        Directory.CreateDirectory(Path.Combine(_root, series.DirectoryName));
        var files = new List<string>();
        for (int i = 0; i < count; i++)
        {
            _seriesContext.Chapters.Add(new SchemaChapter(series, (i + 1).ToString(), i + 1) { Downloaded = true, FileName = $"tracked{i}.cbz" });
            string file = Path.Combine(_root, series.DirectoryName, $"tracked{i}.cbz");
            File.WriteAllText(file, "tracked");
            files.Add(file);
        }

        await _seriesContext.SaveChangesAsync();
        return files;
    }

    [Fact]
    public async Task RemoveOrphanedFiles_WhenMostArchivesLookOrphaned_SkipsTheLibraryUnlessForced()
    {
        await SeedTrackedArchives(1);
        string orphanA = Path.Combine(_root, "a.cbz");
        string orphanB = Path.Combine(_root, "b.cbz");
        File.WriteAllText(orphanA, "a");
        File.WriteAllText(orphanB, "b");

        await OrphanService().RemoveOrphanedFilesAsync(_seriesContext, dryRun: false, force: false, CancellationToken.None);

        Assert.True(File.Exists(orphanA));
        Assert.True(File.Exists(orphanB));

        await OrphanService().RemoveOrphanedFilesAsync(_seriesContext, dryRun: false, force: true, CancellationToken.None);

        Assert.False(File.Exists(orphanA));
        Assert.False(File.Exists(orphanB));
    }

    [Fact]
    public async Task RemoveOrphanedFiles_ADryRunDeletesNothing()
    {
        await SeedTrackedArchives(2);
        string orphan = Path.Combine(_root, "orphan.cbz");
        File.WriteAllText(orphan, "orphan");

        await OrphanService().RemoveOrphanedFilesAsync(_seriesContext, dryRun: true, force: false, CancellationToken.None);

        Assert.True(File.Exists(orphan));
    }

    [Fact]
    public async Task RemoveOrphanedFiles_LeavesFilesThatAreNotArchives()
    {
        await SeedTrackedArchives(1);
        string notes = Path.Combine(_root, "notes.txt");
        File.WriteAllText(notes, "notes");

        await OrphanService().RemoveOrphanedFilesAsync(_seriesContext, dryRun: false, force: false, CancellationToken.None);

        Assert.True(File.Exists(notes));
    }
}
