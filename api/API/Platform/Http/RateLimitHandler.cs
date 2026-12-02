using System.Net;
using System.Threading.RateLimiting;
using log4net;
using API;

namespace API.Platform.Http;

public class RateLimitHandler : DelegatingHandler
{
    // Let solved cookies use the transport's domain/path-aware jar, including across redirects.
    internal CookieContainer? CookieJar => (InnerHandler as HttpClientHandler)?.CookieContainer;
    private ILog Log { get; } = LogManager.GetLogger(typeof(RateLimitHandler));
    private readonly PartitionedRateLimiter<HttpRequestMessage> _limiter;
    private readonly TimeSpan _requestTimeout;

    /// <summary>comichubfree flags an IP after a burst and then serves placeholders, so it needs a far
    /// gentler per-host rate than the default 90/min. Other hosts keep the standard budget.</summary>
    internal const int ComicHubFreeRequestsPerMinute = 20;

    /// <summary>The per-minute request budget for a host: throttled for comichubfree, the default
    /// otherwise. Never raises a host above the caller's default.</summary>
    internal static int RequestsPerMinuteForHost(string host, int defaultRpm) =>
        host.Contains("comichubfree.com", StringComparison.OrdinalIgnoreCase)
            ? Math.Min(defaultRpm, ComicHubFreeRequestsPerMinute)
            : defaultRpm;

    public RateLimitHandler(KenkuSettings settings) : this(settings, new HttpClientHandler())
    {
    }

    /// <summary>
    /// Testable constructor: allows injecting the inner handler (the external HTTP boundary) and
    /// overriding the rate so behaviour can be verified without real network calls.
    /// </summary>
    internal RateLimitHandler(KenkuSettings settings, HttpMessageHandler innerHandler,
        int? requestsPerMinute = null, int queueLimit = 2000, TimeSpan? requestTimeout = null) : base(innerHandler)
    {
        _requestTimeout = requestTimeout ?? TimeSpan.FromSeconds(Constants.HttpRequestTimeout);

        // Calculate tokens per minute. Default is 90.
        int rpm = requestsPerMinute ?? (settings.UserAgent.Equals(KenkuSettings.DefaultUserAgent)
            ? int.Min(Constants.RequestsPerMinute, 90)
            : Constants.RequestsPerMinute);

        // Partition by host so that politeness limits are enforced PER site. A global bucket would let
        // a bulk download from one connector starve requests to every other connector.
        _limiter = PartitionedRateLimiter.Create<HttpRequestMessage, string>(request =>
            RateLimitPartition.GetTokenBucketLimiter(
                request.RequestUri?.Host ?? string.Empty,
                host =>
                {
                    int hostRpm = RequestsPerMinuteForHost(host, rpm);
                    return new TokenBucketRateLimiterOptions
                    {
                        AutoReplenishment = true,
                        // Large QueueLimit to handle batches of chapters (18 chapters * 50 images = 900)
                        QueueLimit = queueLimit,
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        // Replenish every minute to avoid integer division issues with per-second replenishment
                        ReplenishmentPeriod = TimeSpan.FromMinutes(1),
                        TokenLimit = hostRpm,
                        TokensPerPeriod = hostRpm
                    };
                }));
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Log.DebugFormat("Requesting lease {0}", request.RequestUri);

        // Wait for a token under the caller's token only. The queue wait must NOT be charged against the
        // request timeout — a request waiting for the host's bucket to replenish is making progress, not
        // stalling on the network. Charging it was the #31 download loop (cancel → re-queue → repeat).
        using RateLimitLease lease = await _limiter.AcquireAsync(request, permitCount: 1, cancellationToken);

        Log.DebugFormat("Acquired lease {0}", request.RequestUri);

        if (!lease.IsAcquired)
        {
            Log.WarnFormat("Rate limit lease NOT acquired for {0}", request.RequestUri);
            return new(HttpStatusCode.TooManyRequests);
        }

        // The timeout covers only the network send.
        using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(_requestTimeout);
        return await base.SendAsync(request, timeoutCts.Token);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _limiter.Dispose();
        base.Dispose(disposing);
    }
}
