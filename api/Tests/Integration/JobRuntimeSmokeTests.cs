using API.JobRuntime.Interfaces;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using API.Controllers.DTOs;
using API.JobRuntime;
using API.JobRuntime.Handlers;
using API.JobRuntime.Reconcilers;
using API.Schema.JobsContext;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using WireMock.Server;
using Xunit;
using JobEntity = API.Schema.JobsContext.Job;

namespace API.Tests.Integration;

/// <summary>
/// Step-1 real-run gate (parallel strangler + smoke job): a job enqueued through the booted app's real
/// runtime (registry-validated trigger → EF job store → dispatcher → handler) runs to Succeeded, and an
/// unknown job type is rejected at the trust boundary (AF6b).
/// </summary>
public class JobRuntimeSmokeTests : IAsyncLifetime
{
    private sealed class SmokeHandler : IJobHandler
    {
        public string JobType => "smoke";
        public Task ExecuteAsync(JobEntity job, CancellationToken ct) => Task.CompletedTask;
    }

    private readonly WireMockServer _server = WireMockServer.Start();
    private readonly PostgresFixture _postgres = new();
    private string _dbName = null!;
    private KenkuApplicationFactory _app = null!;

    public async Task InitializeAsync()
    {
        _dbName = await _postgres.CreateDatabaseAsync();
        _app = new KenkuApplicationFactory
        {
            OutboundHttpTarget = _server.Url!,
            ExtraJobHandlers = [new SmokeHandler()],
            PostgresConnectionString = _postgres.GetConnectionString(_dbName),
        };
    }

    public async Task DisposeAsync()
    {
        _app.Dispose();
        _server.Stop();
        await _postgres.DropDatabaseAsync(_dbName);
    }

    private static readonly JsonSerializerOptions Json = BuildJson();
    private static JsonSerializerOptions BuildJson()
    {
        var o = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        o.Converters.Add(new JsonStringEnumConverter());
        return o;
    }

    [Fact]
    public async Task TheBootedApp_RunsEveryReconcilerAndSchedule_AndEachTickWorks()
    {
        List<PeriodicTask> tasks = _app.Services.GetServices<PeriodicTask>().ToList();
        string[] names = tasks.Select(t => t.Name).ToArray();

        Assert.Contains(nameof(DownloadReconciler), names);
        Assert.Contains(nameof(MissingCoverReconciler), names);
        Assert.Contains($"schedule:{RefreshDiscoveryFeedHandler.DedupKey}", names);
        Assert.Contains(names, n => n.StartsWith("schedule:cleanup:"));
        Assert.Equal(names.Length, names.Distinct().Count());
        Assert.Single(_app.Services.GetServices<IHostedService>().OfType<PeriodicTaskRunner>());
        foreach (PeriodicTask task in tasks)
        {
            using IServiceScope scope = _app.Services.CreateScope();
            await task.Tick(scope.ServiceProvider, default);
        }
    }

    [Fact]
    public async Task EnqueuedJob_RunsToSucceeded_ThroughTheRealRuntime()
    {
        using var client = _app.CreateClient();

        var enqueue = await client.PostAsJsonAsync("/v2/JobQueue", new { type = "smoke", payload = "{}" });
        Assert.Equal(HttpStatusCode.Created, enqueue.StatusCode);
        var created = JsonSerializer.Deserialize<QueuedJob>(await enqueue.Content.ReadAsStringAsync(), Json)!;
        Assert.Equal(JobStatus.Queued, created.Status);

        // The pool is disabled under RunStartup=false, so drive one dispatcher tick explicitly.
        using (var scope = _app.Services.CreateScope())
            Assert.True(await scope.ServiceProvider.GetRequiredService<Dispatcher>().RunOnceAsync());

        var status = JsonSerializer.Deserialize<QueuedJob>(
            await client.GetStringAsync($"/v2/JobQueue/{created.Key}"), Json)!;
        Assert.Equal(JobStatus.Succeeded, status.Status);
    }

    [Fact]
    public async Task Enqueue_UnknownType_IsRejected()
    {
        using var client = _app.CreateClient();
        var response = await client.PostAsJsonAsync("/v2/JobQueue", new { type = "ghost", payload = "{}" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
