using System.Net;
using API.Schema.LibraryContext.LibraryConnectors;
using API.Integrations.Komga;
using Xunit;

namespace API.Tests.Unit.LibraryServers;

public class KomgaClientTests
{
    private readonly List<HttpRequestMessage> _requests = [];

    private KomgaClient Client() => new(new HttpClient(new FakeHttpMessageHandler(request =>
    {
        _requests.Add(request);
        bool keyed = request.Headers.TryGetValues("X-API-Key", out var keys) && keys.Single() == "key-1";
        if (!keyed)
            return new HttpResponseMessage(HttpStatusCode.Unauthorized);
        return request.RequestUri!.AbsolutePath == "/api/v1/libraries"
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("[{\"id\":\"lib-a\"},{\"id\":\"lib-b\"}]") }
            : new HttpResponseMessage(HttpStatusCode.OK);
    })));

    private static LibraryConnector Komga(string key = "key-1") => new(LibraryType.Komga, "http://komga.test", key);

    [Fact]
    public async Task Test_ChecksTheAccount_WithTheApiKeyHeader()
    {
        Assert.True(await Client().TestAsync(Komga(), default));

        Assert.Equal("http://komga.test/api/v2/users/me", Assert.Single(_requests).RequestUri!.ToString());
    }

    [Fact]
    public async Task Test_FailsForARejectedApiKey()
    {
        Assert.False(await Client().TestAsync(Komga("wrong"), default));
    }

    [Fact]
    public async Task Scan_ListsTheLibraries_WithTheApiKeyHeader()
    {
        await Client().ScanLibrariesAsync(Komga(), default);

        Assert.Equal("/api/v1/libraries", _requests[0].RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task Scan_RequestsAScanOfEveryListedLibrary()
    {
        await Client().ScanLibrariesAsync(Komga(), default);

        Assert.Equal(["/api/v1/libraries/lib-a/scan", "/api/v1/libraries/lib-b/scan"],
            _requests.Where(r => r.Method == HttpMethod.Post).Select(r => r.RequestUri!.AbsolutePath));
    }
}
