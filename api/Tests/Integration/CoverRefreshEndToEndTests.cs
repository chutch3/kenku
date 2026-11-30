using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using API.Controllers.DTOs;
using API.JobRuntime.Handlers;
using API.Schema.SeriesContext;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace API.Tests.Integration;

/// <summary>
/// The refresh-cover action: one call queues a forced cover refresh for the series and answers 202 with
/// the job and where to watch it.
/// </summary>
[Trait("Category", "Integration")]
public class CoverRefreshEndToEndTests() : OutboundHttpIntegrationTest(ConnectorReturning(IntegrationFixtures.WeebCentralFirePunchHtml))
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private async Task<string> AddFirePunch()
    {
        string libraryKey = await SeedLibrary();
        var add = await App.CreateClient().PostAsync(
            $"/v2/Series/unknown/ChangeLibrary/{libraryKey}?connectorName=WeebCentral&connectorSeriesId=wc-1&download=true", null);
        add.EnsureSuccessStatusCode();
        await App.WithJobsContext(async c => { c.JobQueue.RemoveRange(c.JobQueue); return await c.SaveChangesAsync(); });
        return await App.WithSeriesContext(c => c.Series.Where(s => s.Name == "Fire Punch").Select(s => s.Key).SingleAsync());
    }

    [Fact]
    public async Task RefreshCover_QueuesAForcedCoverRefresh_AndPointsAtTheJob()
    {
        string seriesId = await AddFirePunch();

        var response = await App.CreateClient().PostAsync($"/v2/Series/{seriesId}/Cover/Refresh", null);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        QueuedJob? job = await response.Content.ReadFromJsonAsync<QueuedJob>(Json);
        Assert.NotNull(job);
        Assert.Equal(DownloadCoverHandler.Type, job.Type);
        Assert.Equal($"/v2/JobQueue/{job.Key}", response.Headers.Location?.ToString());
        var payload = JsonSerializer.Deserialize<DownloadCoverPayload>(job.Payload);
        Assert.True(payload?.Refresh);
    }

    [Fact]
    public async Task RefreshCover_Twice_ReturnsTheSameQueuedJob()
    {
        string seriesId = await AddFirePunch();

        var first = await (await App.CreateClient().PostAsync($"/v2/Series/{seriesId}/Cover/Refresh", null)).Content.ReadFromJsonAsync<QueuedJob>(Json);
        var second = await (await App.CreateClient().PostAsync($"/v2/Series/{seriesId}/Cover/Refresh", null)).Content.ReadFromJsonAsync<QueuedJob>(Json);

        Assert.Equal(first?.Key, second?.Key);
    }

    [Fact]
    public async Task RefreshCover_ForAnUnknownSeries_Is404()
    {
        var response = await App.CreateClient().PostAsync("/v2/Series/nope/Cover/Refresh", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
