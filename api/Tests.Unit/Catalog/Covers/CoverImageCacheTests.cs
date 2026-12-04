using API.Catalog.Covers;
using API.Schema.SeriesContext;
using API;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace API.Tests.Unit.Catalog.Covers;

public class CoverImageCacheTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"CoverCache_{Guid.NewGuid()}");
    private readonly KenkuSettings _settings;
    private readonly SeriesContext _context = new(new DbContextOptionsBuilder<SeriesContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    public CoverImageCacheTests()
    {
        Directory.CreateDirectory(_root);
        _settings = new KenkuSettings { AppData = _root };
    }

    public void Dispose()
    {
        _context.Dispose();
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    private string[] CacheDirectories =>
        [_settings.CoverImageCacheOriginal, _settings.CoverImageCacheLarge, _settings.CoverImageCacheMedium, _settings.CoverImageCacheSmall];

    [Fact]
    public async Task RemoveUnreferenced_DeletesCachedFilesNoSeriesUses_FromEveryVariant()
    {
        var series = new Series("Dandadan", "Desc", "http://example.com/c.jpg", SeriesReleaseStatus.Continuing, [], [], [], []);
        series.CoverFileNameInCache = "keep.jpg";
        _context.Series.Add(series);
        await _context.SaveChangesAsync();
        foreach (string dir in CacheDirectories)
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "keep.jpg"), "k");
            File.WriteAllText(Path.Combine(dir, "stale.jpg"), "s");
        }

        CoverImageCache.RemoveUnreferenced(_context, _settings);

        foreach (string dir in CacheDirectories)
        {
            Assert.True(File.Exists(Path.Combine(dir, "keep.jpg")));
            Assert.False(File.Exists(Path.Combine(dir, "stale.jpg")));
        }
    }

    [Fact]
    public void RemoveUnreferenced_WhenTheCacheDoesNotExistYet_DoesNothing()
    {
        CoverImageCache.RemoveUnreferenced(_context, _settings);

        Assert.All(CacheDirectories, dir => Assert.False(Directory.Exists(dir)));
    }
}
