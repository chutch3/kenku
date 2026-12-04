using API.Platform.Http;

namespace API.Tests.Integration;

/// <summary>
/// A connector stand-in that still lets MangaDex's API calls reach the WireMock server: requests to
/// api.mangadex.org go there, everything else is answered by <paramref name="connector"/>.
/// </summary>
internal sealed class MangaDexRoutingRequester(IHttpRequester connector, string wireMockUrl) : IHttpRequester
{
    Task<HttpResponseMessage> IHttpRequester.MakeRequest(string url, RequestType requestType, string? referrer,
        CancellationToken? cancellationToken)
    {
        if (!new Uri(url).Host.Equals("api.mangadex.org", StringComparison.OrdinalIgnoreCase))
            return connector.MakeRequest(url, requestType, referrer, cancellationToken);

        return new HttpClient(new HostRewritingHandler(wireMockUrl)).GetAsync(url, cancellationToken ?? CancellationToken.None);
    }
}
