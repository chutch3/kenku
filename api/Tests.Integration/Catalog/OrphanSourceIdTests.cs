using API.Jobs;
using API.Platform;
using API.Catalog;
using API.Schema.SeriesContext;
using API.Sources;
using API.Tests.Integration;
using API;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace API.Tests.Integration.Catalog;

/// <summary>
/// Removing the source ids of connectors that no longer exist. Postgres-only: it uses ExecuteDeleteAsync,
/// which the InMemory provider does not support.
/// </summary>
public class OrphanSourceIdTests : IAsyncLifetime
{
    private readonly PostgresFixture _postgres = new();
    private readonly KenkuSettings _settings = new() { AppData = Path.Combine(Path.GetTempPath(), $"Orphans_{Guid.NewGuid()}") };
    private string _dbName = null!;
    private string _cs = null!;

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(_settings.WorkingDirectory);
        _dbName = await _postgres.CreateDatabaseAsync();
        _cs = _postgres.GetConnectionString(_dbName);
        await using var ctx = NewContext();
        await ctx.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await _postgres.DropDatabaseAsync(_dbName);
        try { Directory.Delete(_settings.AppData, recursive: true); } catch { }
    }

    private SeriesContext NewContext() => new(new DbContextOptionsBuilder<SeriesContext>().UseNpgsql(_cs).Options);

    private SeriesService Service(params string[] presentSources)
    {
        var store = new InMemoryJobStore();
        var clock = new FakeClock();
        return new SeriesService(new SourceRegistry(presentSources.Select(n => new FakeSeriesSource(n, _settings))), store, clock,
            new SeriesJobs(store, clock, _settings), new RunningJobRegistry(), []);
    }

    private async Task SeedSourceIds(params string[] sourceNames)
    {
        await using var ctx = NewContext();
        var series = new Series("Dandadan", "", "", SeriesReleaseStatus.Continuing, [], [], [], []);
        var chapter = new Chapter(series, "1", null);
        ctx.Series.Add(series);
        ctx.Chapters.Add(chapter);
        foreach (string name in sourceNames)
        {
            ctx.SeriesSourceIds.Add(new SourceId<Series>(series, name, $"{name}-id", $"https://{name}.test/series"));
            ctx.ChapterSourceIds.Add(new SourceId<Chapter>(chapter, name, $"{name}-chapter", null));
        }

        await ctx.SaveChangesAsync();
    }

    [Fact]
    public async Task RemoveOrphanSourceIds_DeletesTheIdsOfSourcesThatNoLongerExist_AndKeepsTheRest()
    {
        await SeedSourceIds("Gone", "Present");

        await using (var ctx = NewContext())
            await Service("Present").RemoveOrphanSourceIdsAsync(ctx, _settings, CancellationToken.None);

        await using var verify = NewContext();
        Assert.Equal(["Present"], await verify.SeriesSourceIds.Select(i => i.SeriesSourceName).ToListAsync());
        Assert.Equal(["Present"], await verify.ChapterSourceIds.Select(i => i.SeriesSourceName).ToListAsync());
    }

    [Fact]
    public async Task RemoveOrphanSourceIds_WritesTheSeriesItIsAboutToDetachToAFileFirst()
    {
        await SeedSourceIds("Gone");

        await using (var ctx = NewContext())
            await Service().RemoveOrphanSourceIdsAsync(ctx, _settings, CancellationToken.None);

        string file = Assert.Single(Directory.GetFiles(_settings.WorkingDirectory, "deletedSeries-*.txt"));
        Assert.Equal(["Gone-Gone-id-Dandadan-https://Gone.test/series"], await File.ReadAllLinesAsync(file));
    }

    [Fact]
    public async Task RemoveOrphanSourceIds_WhenNothingIsOrphaned_WritesNoFile()
    {
        await SeedSourceIds("Present");

        await using (var ctx = NewContext())
            await Service("Present").RemoveOrphanSourceIdsAsync(ctx, _settings, CancellationToken.None);

        Assert.Empty(Directory.GetFiles(_settings.WorkingDirectory));
    }
}
