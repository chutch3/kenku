using System.Net;
using Microsoft.Extensions.DependencyInjection;
using WireMock.Server;
using Xunit;
using API.Platform.Http;
using API.Tests.Integration;

namespace API.Tests.Integration.Platform.Http;

/// <summary>
/// AF2b wiring (the #31 download loop). Boots the real app so DI composes IHttpRequester over
/// RateLimitHandler exactly as in production, faking only the network edge. Proves the rate-limit queue
/// wait is not charged against the request timeout: a request merely waiting for a token survives the
/// timeout window and is stopped only by real (worker) cancellation.
/// </summary>
public class DownloadRateLimitWiringTests : IAsyncLifetime
{
    private readonly WireMockServer _server = WireMockServer.Start();
    private readonly PostgresFixture _postgres = new();
    private string _dbName = null!;
    private KenkuApplicationFactory _app = null!;

    public async Task InitializeAsync()
    {
        _dbName = await _postgres.CreateDatabaseAsync();
        var inner = new FakeHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        _app = new KenkuApplicationFactory
        {
            OutboundHttpTarget = _server.Url!,
            RateLimit = (inner, RequestsPerMinute: 1, QueueLimit: 10, RequestTimeout: TimeSpan.FromMilliseconds(300)),
            PostgresConnectionString = _postgres.GetConnectionString(_dbName),
        };
    }

    public async Task DisposeAsync()
    {
        _app.Dispose();
        _server.Stop();
        await _postgres.DropDatabaseAsync(_dbName);
    }

    [Fact]
    public async Task RateLimitQueueWait_IsNotChargedAgainstTheRequestTimeout()
    {
        var requester = _app.Services.GetRequiredService<IHttpRequester>();

        HttpResponseMessage first = await requester.MakeRequest("http://img.test/1", RequestType.SeriesImage);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        // The second request to the same host has no token and must wait ~1 minute for replenishment. The
        // instant network plus the 300ms request timeout must NOT cancel it.
        using var cts = new CancellationTokenSource();
        Task<HttpResponseMessage> second = requester.MakeRequest("http://img.test/2", RequestType.SeriesImage, cancellationToken: cts.Token);
        await Task.Delay(TimeSpan.FromMilliseconds(750));
        Assert.False(second.IsCompleted);

        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => second);
    }
}
