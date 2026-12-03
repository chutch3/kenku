using API.Schema.SeriesContext;
using API;
using API.Library;
using API.Library.Layout;
using API.Library.Layout.Dtos;
using API.Platform;
using API.Jobs;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchemaSeries = API.Schema.SeriesContext.Series;
using SchemaFileLibrary = API.Schema.SeriesContext.FileLibrary;
using SchemaChapter = API.Schema.SeriesContext.Chapter;

namespace API.Tests.Unit.Library.Layout;

public class LayoutControllerTests : IDisposable
{
    private readonly string _tempDir;

    public LayoutControllerTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, true);
    }

    private SeriesContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<SeriesContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new SeriesContext(options);
    }

    private (LayoutController controller, InMemoryJobStore jobStore) CreateController(SeriesContext ctx)
    {
        var settings = new KenkuSettings { AppData = _tempDir };
        var jobStore = new InMemoryJobStore();
        var controller = new LayoutController(ctx, new LibraryService(settings, jobStore, new SystemClock()));
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext()
        };
        return (controller, jobStore);
    }

    private SchemaFileLibrary MakeLibrary()
    {
        var libPath = Path.Combine(_tempDir, "lib");
        Directory.CreateDirectory(libPath);
        return new SchemaFileLibrary(libPath, "TestLib");
    }

    private static SchemaSeries MakeTestSeries(string name, SchemaFileLibrary library)
        => new(name, "", "http://example.com/img.jpg", SeriesReleaseStatus.Continuing, [], [], [], [], library);

    [Fact]
    public async Task GetReorganizePreview_WhenMangaNotFound_Returns404()
    {
        using var ctx = CreateContext();
        var (controller, _) = CreateController(ctx);

        var result = await controller.GetReorganizePreview("nonexistent-id");

        Assert.IsType<NotFound<string>>(result.Result);
    }

    [Fact]
    public async Task GetReorganizePreview_WhenAllFilesCorrect_ReturnsEmptyLists()
    {
        using var ctx = CreateContext();
        var library = MakeLibrary();
        ctx.FileLibraries.Add(library);
        var manga = MakeTestSeries("Fullmetal Alchemist", library);
        ctx.Series.Add(manga);

        var settings = new KenkuSettings();
        var ch = new SchemaChapter(manga,"1", 1);
        ch.FileName = ch.GetArchiveFileName(settings.ChapterNamingScheme);
        ctx.Chapters.Add(ch);
        await ctx.SaveChangesAsync();

        var (controller, _) = CreateController(ctx);
        var result = await controller.GetReorganizePreview(manga.Key);

        var ok = Assert.IsType<Ok<ReorganizePreviewResult>>(result.Result);
        Assert.Empty(ok.Value!.Moves);
        Assert.Empty(ok.Value.Creates);
        Assert.Empty(ok.Value.Deletes);
    }

    [Fact]
    public async Task GetReorganizePreview_WhenFilesMisplaced_ReturnsMoveList()
    {
        using var ctx = CreateContext();
        var library = MakeLibrary();
        ctx.FileLibraries.Add(library);
        var manga = MakeTestSeries("Dragon Ball", library);
        ctx.Series.Add(manga);

        var ch = new SchemaChapter(manga,"5", 2);
        ch.FileName = "wrong_name.cbz"; // does not match computed name
        ctx.Chapters.Add(ch);
        await ctx.SaveChangesAsync();

        var (controller, _) = CreateController(ctx);
        var result = await controller.GetReorganizePreview(manga.Key);

        var ok = Assert.IsType<Ok<ReorganizePreviewResult>>(result.Result);
        Assert.Single(ok.Value!.Moves);
        Assert.EndsWith("wrong_name.cbz", ok.Value.Moves[0].From);
    }

    [Fact]
    public async Task GetReorganizePreview_SkipsBundledChapters()
    {
        using var ctx = CreateContext();
        var library = MakeLibrary();
        ctx.FileLibraries.Add(library);
        var manga = MakeTestSeries("Attack on Titan", library);
        ctx.Series.Add(manga);

        var ch = new SchemaChapter(manga,"1", 1);
        ch.FileName = "wrong_name.cbz";
        ch.IsBundled = true; // bundled — skip
        ctx.Chapters.Add(ch);
        await ctx.SaveChangesAsync();

        var (controller, _) = CreateController(ctx);
        var result = await controller.GetReorganizePreview(manga.Key);

        var ok = Assert.IsType<Ok<ReorganizePreviewResult>>(result.Result);
        Assert.Empty(ok.Value!.Moves);
    }

    [Fact]
    public async Task PostReorganize_WhenMangaNotFound_Returns404()
    {
        using var ctx = CreateContext();
        var (controller, _) = CreateController(ctx);

        var result = await controller.PostReorganize("nonexistent-id");

        Assert.IsType<NotFound<string>>(result.Result);
    }

    [Fact]
    public async Task PostReorganize_WhenFilesNeedMoving_EnqueuesPlacementJobs()
    {
        using var ctx = CreateContext();
        var library = MakeLibrary();
        ctx.FileLibraries.Add(library);
        var manga = MakeTestSeries("Hunter x Hunter", library);
        ctx.Series.Add(manga);

        var ch1 = new SchemaChapter(manga,"1", 1);
        ch1.FileName = "wrong1.cbz";
        var ch2 = new SchemaChapter(manga,"2", 1);
        ch2.FileName = "wrong2.cbz";
        ctx.Chapters.AddRange(ch1, ch2);
        await ctx.SaveChangesAsync();

        var (controller, jobStore) = CreateController(ctx);
        var result = await controller.PostReorganize(manga.Key);

        var accepted = Assert.IsType<Accepted<ReorganizeJobResult>>(result.Result);
        Assert.NotNull(accepted.Value);
        Assert.NotNull(accepted.Value!.JobId);
        var jobs = await jobStore.GetAllAsync();
        Assert.Equal(2, jobs.Count);
        Assert.All(jobs, j => Assert.Equal(PlaceChapterFileHandler.Type, j.Type));
    }

    [Fact]
    public async Task PostReorganize_WhenNothingToMove_Returns200WithEmptyResult()
    {
        using var ctx = CreateContext();
        var library = MakeLibrary();
        ctx.FileLibraries.Add(library);
        var manga = MakeTestSeries("Fairy Tail", library);
        ctx.Series.Add(manga);

        var settings = new KenkuSettings();
        var ch = new SchemaChapter(manga,"1", 1);
        ch.FileName = ch.GetArchiveFileName(settings.ChapterNamingScheme);
        ctx.Chapters.Add(ch);
        await ctx.SaveChangesAsync();

        var (controller, jobStore) = CreateController(ctx);
        var result = await controller.PostReorganize(manga.Key);

        var ok = Assert.IsType<Ok<ReorganizeJobResult>>(result.Result);
        Assert.NotNull(ok.Value);
        Assert.Empty(await jobStore.GetAllAsync());
    }

    [Fact]
    public async Task PutLibraryLayout_WhenMangaNotFound_Returns404()
    {
        using var ctx = CreateContext();
        var (controller, _) = CreateController(ctx);

        var result = await controller.PutLibraryLayout("nonexistent-id", new API.Library.Layout.PutLibraryLayoutRecord(API.Schema.SeriesContext.LibraryLayout.VolumeFolder));

        Assert.IsType<NotFound<string>>(result.Result);
    }

    [Fact]
    public async Task PutLibraryLayout_StoresPreferenceInDb()
    {
        using var ctx = CreateContext();
        var library = MakeLibrary();
        ctx.FileLibraries.Add(library);
        var manga = MakeTestSeries("Naruto", library);
        ctx.Series.Add(manga);
        await ctx.SaveChangesAsync();

        var (controller, _) = CreateController(ctx);
        var result = await controller.PutLibraryLayout(manga.Key, new API.Library.Layout.PutLibraryLayoutRecord(API.Schema.SeriesContext.LibraryLayout.VolumeFolder));

        Assert.IsType<Ok<API.Library.Layout.Dtos.LibraryLayoutResult>>(result.Result);

        // Verify DB state persisted
        var updated = await ctx.Series.FindAsync(manga.Key);
        Assert.NotNull(updated);
        Assert.Equal(API.Schema.SeriesContext.LibraryLayout.VolumeFolder, updated!.LibraryLayout);
    }

    [Fact]
    public async Task PutLibraryLayout_ReturnsPreviewWithNewLayout()
    {
        using var ctx = CreateContext();
        var library = MakeLibrary();
        ctx.FileLibraries.Add(library);
        var manga = MakeTestSeries("Bleach", library);
        ctx.Series.Add(manga);

        // Chapter with volume 1 — under VolumeFolder layout, target path should contain "Vol 1"
        var ch = new SchemaChapter(manga, "1", 1);
        ch.FileName = ch.GetArchiveFileName(new KenkuSettings().ChapterNamingScheme); // flat path
        ctx.Chapters.Add(ch);
        await ctx.SaveChangesAsync();

        var (controller, _) = CreateController(ctx);
        var result = await controller.PutLibraryLayout(manga.Key, new API.Library.Layout.PutLibraryLayoutRecord(API.Schema.SeriesContext.LibraryLayout.VolumeFolder));

        var ok = Assert.IsType<Ok<API.Library.Layout.Dtos.LibraryLayoutResult>>(result.Result);
        Assert.NotNull(ok.Value);
        // The layout field in the response should reflect what was set
        Assert.Equal("VolumeFolder", ok.Value!.Layout);
        // The preview should show moves (flat → Vol 1 subdir)
        Assert.NotNull(ok.Value.ReorganizePreview);
        Assert.Single(ok.Value.ReorganizePreview.Moves);
        Assert.Contains("Vol 1", ok.Value.ReorganizePreview.Moves[0].To);
    }

    [Fact]
    public async Task PutLibraryLayout_DoesNotMoveFiles()
    {
        using var ctx = CreateContext();
        var library = MakeLibrary();
        ctx.FileLibraries.Add(library);
        var manga = MakeTestSeries("One Piece", library);
        ctx.Series.Add(manga);

        var ch = new SchemaChapter(manga, "1", 1);
        ch.FileName = "wrong.cbz";
        ctx.Chapters.Add(ch);
        await ctx.SaveChangesAsync();

        var (controller, jobStore) = CreateController(ctx);
        await controller.PutLibraryLayout(manga.Key, new API.Library.Layout.PutLibraryLayoutRecord(API.Schema.SeriesContext.LibraryLayout.VolumeFolder));

        // No placement jobs should be enqueued
        Assert.Empty(await jobStore.GetAllAsync());
    }

    [Fact]
    public async Task GetReorganizePreview_WithVolumeFolderLayout_UsesSubdirectoryPaths()
    {
        using var ctx = CreateContext();
        var library = MakeLibrary();
        ctx.FileLibraries.Add(library);
        var manga = MakeTestSeries("Dragon Ball Z", library);
        manga.LibraryLayout = API.Schema.SeriesContext.LibraryLayout.VolumeFolder;
        ctx.Series.Add(manga);

        var ch = new SchemaChapter(manga, "1", 3);
        ch.FileName = "wrong.cbz"; // current flat path, triggers a move
        ctx.Chapters.Add(ch);
        await ctx.SaveChangesAsync();

        var (controller, _) = CreateController(ctx);
        var result = await controller.GetReorganizePreview(manga.Key);

        var ok = Assert.IsType<Ok<ReorganizePreviewResult>>(result.Result);
        Assert.Single(ok.Value!.Moves);
        // Target path should go into a "Vol 3" subdirectory
        Assert.Contains("Vol 3", ok.Value.Moves[0].To);
    }

    [Fact]
    public async Task GetReorganizePreview_WithNullVolumeNumber_AlwaysFlatRegardlessOfLayout()
    {
        using var ctx = CreateContext();
        var library = MakeLibrary();
        ctx.FileLibraries.Add(library);
        var manga = MakeTestSeries("Vinland Saga", library);
        manga.LibraryLayout = API.Schema.SeriesContext.LibraryLayout.VolumeFolder;
        ctx.Series.Add(manga);

        // Chapter with null volume number — must not go into a volume subfolder
        var ch = new SchemaChapter(manga, "1", null);
        ch.FileName = "wrong.cbz";
        ctx.Chapters.Add(ch);
        await ctx.SaveChangesAsync();

        var (controller, _) = CreateController(ctx);
        var result = await controller.GetReorganizePreview(manga.Key);

        var ok = Assert.IsType<Ok<ReorganizePreviewResult>>(result.Result);
        Assert.Single(ok.Value!.Moves);
        // Target path should be directly under manga dir, NOT in a Vol subfolder
        string toPath = ok.Value.Moves[0].To;
        string mangaDir = manga.FullDirectoryPath;
        string relative = Path.GetRelativePath(mangaDir, toPath);
        // relative path must have no directory separator (i.e., it's flat)
        Assert.DoesNotContain(Path.DirectorySeparatorChar.ToString(), relative);
    }
}
