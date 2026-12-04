using API.Catalog;
using API.Jobs;
using API.Library;
using API.Platform;
using API.Schema.JobsContext;
using API.Schema.NotificationsContext;
using API.Sources;
using API;
using API.Admin;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using JobEntity = API.Schema.JobsContext.Job;

namespace API.Tests.Integration.Admin;

/// <summary>
/// The Cleanup job dispatches each kind to the domain that owns the data. Postgres-only: the deletes use
/// ExecuteDeleteAsync, which the InMemory provider does not support.
/// </summary>
public class CleanupHandlerTests : IAsyncLifetime
{
    private readonly PostgresFixture _postgres = new();
    private string _jobsDb = null!;
    private string _notificationsDb = null!;
    private readonly string _seriesDb = Guid.NewGuid().ToString();

    public async Task InitializeAsync()
    {
        _jobsDb = await _postgres.CreateDatabaseAsync();
        _notificationsDb = await _postgres.CreateDatabaseAsync();
        await using (var jobs = NewJobs())
            await jobs.Database.MigrateAsync();
        await using (var notifications = NewNotifications())
            await notifications.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await _postgres.DropDatabaseAsync(_jobsDb);
        await _postgres.DropDatabaseAsync(_notificationsDb);
    }

    private JobsContext NewJobs() => new(new DbContextOptionsBuilder<JobsContext>()
        .UseNpgsql(_postgres.GetConnectionString(_jobsDb)).Options);

    private NotificationsContext NewNotifications() => new(new DbContextOptionsBuilder<NotificationsContext>()
        .UseNpgsql(_postgres.GetConnectionString(_notificationsDb)).Options);

    private ServiceProvider Provider(IClock clock, KenkuSettings settings)
    {
        var store = new InMemoryJobStore();
        var services = new ServiceCollection();
        services.AddScoped(_ => NewJobs());
        services.AddScoped(_ => NewNotifications());
        services.AddScoped<IJobStore, EfJobStore>();
        services.AddSingleton(clock);
        services.AddSingleton(settings);
        services.AddSingleton(new LibraryService(settings, store, clock));
        services.AddSingleton(new SeriesService(new SourceRegistry([]), store, clock, new SeriesJobs(store, clock, settings),
            new RunningJobRegistry(), []));
        services.AddDbContext<API.Schema.SeriesContext.SeriesContext>(o => o.UseInMemoryDatabase(_seriesDb));
        services.AddScoped<CleanupHandler>();
        return services.BuildServiceProvider();
    }

    private static async Task Run(ServiceProvider provider, DateTime now, CleanupKind kind, bool dryRun = false, bool force = false)
    {
        using var scope = provider.CreateScope();
        await scope.ServiceProvider.GetRequiredService<CleanupHandler>().ExecuteAsync(
            new JobEntity(CleanupHandler.Type, CleanupHandler.PayloadFor(kind, dryRun, force), now), CancellationToken.None);
    }

    [Fact]
    public async Task CompletedJobs_ArePrunedByTheConfiguredRetention()
    {
        var now = new DateTime(2026, 6, 8, 12, 0, 0, DateTimeKind.Utc);
        var twoDaysOld = now.AddDays(-2);
        await using (var seed = NewJobs())
        {
            seed.JobQueue.AddRange(
                new JobEntity("CountingJob", "{}", twoDaysOld) { Status = JobStatus.Succeeded, FinishedAt = twoDaysOld },
                new JobEntity("CountingJob", "{}", now) { Status = JobStatus.Succeeded, FinishedAt = now.AddHours(-1) });
            await seed.SaveChangesAsync();
        }

        await using (var provider = Provider(new FakeClock(now), new KenkuSettings { CompletedJobRetentionDays = 1 }))
            await Run(provider, now, CleanupKind.CompletedJobs);

        await using var verify = NewJobs();
        var remaining = Assert.Single(await verify.JobQueue.ToListAsync());
        Assert.Equal(now.AddHours(-1), remaining.FinishedAt);
    }

    [Fact]
    public async Task OldNotifications_RemovesTheSentOnesAndKeepsThePendingOnes()
    {
        var now = new DateTime(2026, 6, 8, 12, 0, 0, DateTimeKind.Utc);
        await using (var seed = NewNotifications())
        {
            seed.Notifications.AddRange(new Notification("sent") { IsSent = true }, new Notification("pending"));
            await seed.SaveChangesAsync();
        }

        await using (var provider = Provider(new FakeClock(now), new KenkuSettings()))
            await Run(provider, now, CleanupKind.OldNotifications);

        await using var verify = NewNotifications();
        Assert.Equal("pending", Assert.Single(await verify.Notifications.ToListAsync()).Title);
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    public async Task OrphanedFiles_ArePassedTheDryRunAndForceFlagsOfThePayload(bool dryRun, bool force, bool orphanSurvives)
    {
        var now = new DateTime(2026, 6, 8, 12, 0, 0, DateTimeKind.Utc);
        string root = Path.Combine(Path.GetTempPath(), $"CleanupHandler_{Guid.NewGuid()}");
        Directory.CreateDirectory(root);
        try
        {
            var library = new API.Schema.SeriesContext.FileLibrary(root, "Library");
            var series = new API.Schema.SeriesContext.Series("Dandadan", "", "", API.Schema.SeriesContext.SeriesReleaseStatus.Continuing,
                [], [], [], [], library);
            Directory.CreateDirectory(Path.Combine(root, series.DirectoryName));
            await using (var seed = new API.Schema.SeriesContext.SeriesContext(
                             new DbContextOptionsBuilder<API.Schema.SeriesContext.SeriesContext>().UseInMemoryDatabase(_seriesDb).Options))
            {
                seed.FileLibraries.Add(library);
                seed.Series.Add(series);
                for (int i = 0; i < 2; i++)
                {
                    seed.Chapters.Add(new API.Schema.SeriesContext.Chapter(series, (i + 1).ToString(), i + 1) { Downloaded = true, FileName = $"tracked{i}.cbz" });
                    File.WriteAllText(Path.Combine(root, series.DirectoryName, $"tracked{i}.cbz"), "tracked");
                }

                await seed.SaveChangesAsync();
            }

            string orphan = Path.Combine(root, "orphan.cbz");
            File.WriteAllText(orphan, "orphan");

            await using (var provider = Provider(new FakeClock(now), new KenkuSettings()))
                await Run(provider, now, CleanupKind.OrphanedFiles, dryRun, force);

            Assert.Equal(orphanSurvives, File.Exists(orphan));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
