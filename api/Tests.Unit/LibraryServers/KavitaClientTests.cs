using System.Net;
using API.Schema.LibraryContext.LibraryConnectors;
using API;
using API.Integrations.Kavita;
using Xunit;

namespace API.Tests.Unit.LibraryServers;

public class KavitaClientTests
{
    private readonly List<HttpRequestMessage> _requests = [];
    private readonly Dictionary<HttpRequestMessage, string> _bodies = [];
    private bool _keyAccepted = true;

    private KavitaClient Client() => new(new HttpClient(new FakeHttpMessageHandler(request =>
    {
        _requests.Add(request);
        _bodies[request] = request.Content?.ReadAsStringAsync().Result ?? "";
        string path = request.RequestUri!.AbsolutePath;
        if (path == "/api/Plugin/authenticate")
            return _keyAccepted
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"token\":\"jwt-1\"}") }
                : new HttpResponseMessage(HttpStatusCode.Unauthorized);
        if (path == "/api/Library/libraries")
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("[{\"id\":1},{\"id\":2}]") };
        return new HttpResponseMessage(request.Headers.Authorization?.Parameter == "jwt-1" ? HttpStatusCode.OK : HttpStatusCode.Unauthorized);
    })));

    private static LibraryConnector Kavita() => new(LibraryType.Kavita, "http://kavita.test/", "key-1");

    [Fact]
    public async Task Test_AuthenticatesWithTheApiKey_ThenChecksTheAccountWithTheToken()
    {
        Assert.True(await Client().TestAsync(Kavita(), default));

        Assert.Equal("http://kavita.test/api/Plugin/authenticate?apiKey=key-1&pluginName=Kenku", _requests[0].RequestUri!.ToString());
        Assert.Equal("/api/Account", _requests[1].RequestUri!.AbsolutePath);
        Assert.Equal(("Bearer", "jwt-1"), (_requests[1].Headers.Authorization!.Scheme, _requests[1].Headers.Authorization.Parameter));
    }

    [Fact]
    public async Task Test_FailsForARejectedApiKey()
    {
        _keyAccepted = false;

        Assert.False(await Client().TestAsync(Kavita(), default));
    }

    [Fact]
    public async Task Scan_ListsTheLibraries_AndRequestsAScan_WithTheToken()
    {
        await Client().ScanLibrariesAsync(Kavita(), default);

        Assert.Contains(_requests, r => r.Method == HttpMethod.Get && r.RequestUri!.AbsolutePath == "/api/Library/libraries");
        HttpRequestMessage scan = Assert.Single(_requests, r => r.RequestUri!.AbsolutePath == "/api/Library/scan-multiple");
        Assert.Equal(HttpMethod.Post, scan.Method);
        Assert.Equal("jwt-1", scan.Headers.Authorization!.Parameter);
    }

    [Fact]
    public async Task Scan_AsksForEveryListedLibrary_ById()
    {
        await Client().ScanLibrariesAsync(Kavita(), default);

        HttpRequestMessage scan = Assert.Single(_requests, r => r.RequestUri!.AbsolutePath == "/api/Library/scan-multiple");
        Assert.Equal("{\"ids\":[1,2]}", _bodies[scan]);
    }
}
