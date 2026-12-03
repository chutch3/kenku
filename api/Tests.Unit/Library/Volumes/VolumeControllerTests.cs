using API.Schema.SeriesContext;
using API;
using API.Library.Layout;
using API.Library.Layout.Dtos;
using API.Library.Volumes;
using API.Library.Volumes.Dtos;
using API.Platform;
using API.Jobs;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SchemaSeries = API.Schema.SeriesContext.Series;
using SchemaFileLibrary = API.Schema.SeriesContext.FileLibrary;
using SchemaChapter = API.Schema.SeriesContext.Chapter;

namespace API.Tests.Unit.Library.Volumes;

public class VolumeControllerTests : IDisposable
{
    private readonly string _tempDir;

    public VolumeControllerTests()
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

    private (VolumeController controller, InMemoryJobStore jobStore) CreateController(SeriesContext ctx)
    {
        var settings = new KenkuSettings { AppData = _tempDir };
        var jobStore = new InMemoryJobStore();
        var controller = new VolumeController(ctx, settings, jobStore, new SystemClock());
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

    // ──────────────────────────────────────────────────────
    // GET /volumes
    // ──────────────────────────────────────────────────────

    [Fact]
    public async Task GetVolumes_WhenMangaNotFound_Returns404()
    {
        using var ctx = CreateContext();
        var (controller, _) = CreateController(ctx);

        var result = await controller.GetVolumes("nonexistent-id");

        Assert.IsType<NotFound<string>>(result.Result);
    }

    [Fact]
    public async Task GetVolumes_SurfacesBundleStateAndDownloadedCountPerVolume()
    {
        using var ctx = CreateContext();
        var library = MakeLibrary();
        ctx.FileLibraries.Add(library);
        var manga = MakeTestSeries("One Piece", library);
        manga.LibraryLayout = LibraryLayout.VolumeCBZ;
        ctx.Series.Add(manga);

        var scheme = new KenkuSettings().ChapterNamingScheme;
        var c1 = new SchemaChapter(manga, "1", 1) { Downloaded = true };
        c1.FileName = c1.GetArchiveFileName(scheme);
        var c2 = new SchemaChapter(manga, "2", 1) { Downloaded = true };
        c2.FileName = c2.GetArchiveFileName(scheme);
        // Volume 2 exists but is incomplete → volume 1 is closed (ready), volume 2 is incomplete.
        var c3 = new SchemaChapter(manga, "3", 2) { Downloaded = false };
        ctx.Chapters.AddRange(c1, c2, c3);
        await ctx.SaveChangesAsync();

        var (controller, _) = CreateController(ctx);
        var result = await controller.GetVolumes(manga.Key);

        var ok = Assert.IsType<Ok<VolumeListResult>>(result.Result);
        var v1 = ok.Value!.Volumes.Single(v => v.VolumeNumber == 1);
        Assert.Equal(VolumeBundleState.ReadyToBundle, v1.BundleState);
        Assert.Equal(2, v1.DownloadedChapterCount);
        Assert.False(string.IsNullOrWhiteSpace(v1.BundleReason));

        var v2 = ok.Value.Volumes.Single(v => v.VolumeNumber == 2);
        Assert.Equal(VolumeBundleState.Incomplete, v2.BundleState);
        Assert.Equal(0, v2.DownloadedChapterCount);
    }

    [Fact]
    public async Task GetVolumes_ReturnsChaptersGroupedByVolume()
    {
        using var ctx = CreateContext();
        var library = MakeLibrary();
        ctx.FileLibraries.Add(library);
        var manga = MakeTestSeries("One Piece", library);
        ctx.Series.Add(manga);

        var ch1 = new SchemaChapter(manga,"1", 1);
        ch1.FileName = ch1.GetArchiveFileName(new KenkuSettings().ChapterNamingScheme);
        var ch2 = new SchemaChapter(manga,"2", 1);
        ch2.FileName = ch2.GetArchiveFileName(new KenkuSettings().ChapterNamingScheme);
        var ch3 = new SchemaChapter(manga,"10", 2);
        ch3.FileName = ch3.GetArchiveFileName(new KenkuSettings().ChapterNamingScheme);
        ctx.Chapters.AddRange(ch1, ch2, ch3);
        await ctx.SaveChangesAsync();

        var (controller, _) = CreateController(ctx);
        var result = await controller.GetVolumes(manga.Key);

        var ok = Assert.IsType<Ok<VolumeListResult>>(result.Result);
        Assert.NotNull(ok.Value);
        Assert.Equal(2, ok.Value!.Volumes.Count);

        var vol1 = ok.Value.Volumes.First(v => v.VolumeNumber == 1);
        Assert.Equal(2, vol1.ChapterCount);
        Assert.Equal(2, vol1.Chapters.Count);

        var vol2 = ok.Value.Volumes.First(v => v.VolumeNumber == 2);
        Assert.Equal(1, vol2.ChapterCount);
    }

    [Fact]
    public async Task GetVolumes_FilesNeedReorganizing_CountsOnlyMismatchedFileNames()
    {
        // No disk files created — verifies it's a pure string comparison
        using var ctx = CreateContext();
        var library = MakeLibrary();
        ctx.FileLibraries.Add(library);
        var manga = MakeTestSeries("Berserk", library);
        ctx.Series.Add(manga);

        var settings = new KenkuSettings();
        var chGood = new SchemaChapter(manga,"1", 1);
        chGood.FileName = chGood.GetArchiveFileName(settings.ChapterNamingScheme); // correct name
        var chBad = new SchemaChapter(manga,"2", 1);
        chBad.FileName = "wrong_name.cbz"; // mismatched

        ctx.Chapters.AddRange(chGood, chBad);
        await ctx.SaveChangesAsync();

        var (controller, _) = CreateController(ctx);
        var result = await controller.GetVolumes(manga.Key);

        var ok = Assert.IsType<Ok<VolumeListResult>>(result.Result);
        Assert.Equal(1, ok.Value!.FilesNeedReorganizing);
    }

    [Fact]
    public async Task GetVolumes_UnassignedChapters_IncludedInUnassigned()
    {
        using var ctx = CreateContext();
        var library = MakeLibrary();
        ctx.FileLibraries.Add(library);
        var manga = MakeTestSeries("Naruto", library);
        ctx.Series.Add(manga);

        var chAssigned = new SchemaChapter(manga,"1", 1);
        chAssigned.FileName = chAssigned.GetArchiveFileName(new KenkuSettings().ChapterNamingScheme);
        var chUnassigned = new SchemaChapter(manga,"99", null); // no volume
        chUnassigned.FileName = chUnassigned.GetArchiveFileName(new KenkuSettings().ChapterNamingScheme);

        ctx.Chapters.AddRange(chAssigned, chUnassigned);
        await ctx.SaveChangesAsync();

        var (controller, _) = CreateController(ctx);
        var result = await controller.GetVolumes(manga.Key);

        var ok = Assert.IsType<Ok<VolumeListResult>>(result.Result);
        Assert.Single(ok.Value!.Volumes);
        Assert.Single(ok.Value.Unassigned);
        Assert.Equal(chUnassigned.Key, ok.Value.Unassigned[0].ChapterId);
    }

    [Fact]
    public async Task GetVolumes_BundledChapters_CorrectlyTagged()
    {
        using var ctx = CreateContext();
        var library = MakeLibrary();
        ctx.FileLibraries.Add(library);
        var manga = MakeTestSeries("Bleach", library);
        ctx.Series.Add(manga);

        var ch = new SchemaChapter(manga,"1", 1);
        ch.FileName = ch.GetArchiveFileName(new KenkuSettings().ChapterNamingScheme);
        ch.IsBundled = true;
        ctx.Chapters.Add(ch);

        var volMeta = new VolumeMetadata(manga, 1);
        volMeta.ArchiveFileName = "Bleach Vol.1.cbz"; // non-null means bundled
        ctx.VolumeMetadata.Add(volMeta);
        await ctx.SaveChangesAsync();

        var (controller, _) = CreateController(ctx);
        var result = await controller.GetVolumes(manga.Key);

        var ok = Assert.IsType<Ok<VolumeListResult>>(result.Result);
        var vol1 = ok.Value!.Volumes.Single(v => v.VolumeNumber == 1);
        Assert.True(vol1.IsBundled);
        Assert.NotNull(vol1.ArchiveFileName);
        Assert.True(vol1.Chapters[0].IsBundled);
    }

    [Fact]
    public async Task GetVolumes_VolumeMetadata_TitleIncluded()
    {
        using var ctx = CreateContext();
        var library = MakeLibrary();
        ctx.FileLibraries.Add(library);
        var manga = MakeTestSeries("Vinland Saga", library);
        ctx.Series.Add(manga);

        var ch = new SchemaChapter(manga,"1", 3);
        ch.FileName = ch.GetArchiveFileName(new KenkuSettings().ChapterNamingScheme);
        ctx.Chapters.Add(ch);

        var volMeta = new VolumeMetadata(manga, 3, "Slave");
        ctx.VolumeMetadata.Add(volMeta);
        await ctx.SaveChangesAsync();

        var (controller, _) = CreateController(ctx);
        var result = await controller.GetVolumes(manga.Key);

        var ok = Assert.IsType<Ok<VolumeListResult>>(result.Result);
        var vol3 = ok.Value!.Volumes.Single(v => v.VolumeNumber == 3);
        Assert.Equal("Slave", vol3.Title);
    }

    // ──────────────────────────────────────────────────────
    // GET /volumes — LibraryLayout in response
    // ──────────────────────────────────────────────────────

    [Fact]
    public async Task GetVolumes_IncludesLibraryLayoutInResponse()
    {
        using var ctx = CreateContext();
        var library = MakeLibrary();
        ctx.FileLibraries.Add(library);
        var manga = MakeTestSeries("Berserk", library);
        manga.LibraryLayout = API.Schema.SeriesContext.LibraryLayout.VolumeFolder;
        ctx.Series.Add(manga);
        await ctx.SaveChangesAsync();

        var (controller, _) = CreateController(ctx);
        var result = await controller.GetVolumes(manga.Key);

        var ok = Assert.IsType<Ok<VolumeListResult>>(result.Result);
        Assert.Equal(API.Schema.SeriesContext.LibraryLayout.VolumeFolder, ok.Value!.Layout);
    }
}
