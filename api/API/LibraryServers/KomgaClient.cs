using API.LibraryServers.Interfaces;
using API.Schema.LibraryContext.LibraryConnectors;
using log4net;
using Newtonsoft.Json.Linq;

namespace API.LibraryServers;

/// <summary>Komga: the connector's API key is sent as <c>X-API-Key</c> on each call.</summary>
public class KomgaClient(HttpClient http) : ILibraryServerClient
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(KomgaClient));

    public LibraryType Type => LibraryType.Komga;

    public async Task ScanLibrariesAsync(LibraryConnector connector, CancellationToken ct)
    {
        Log.Debug("Updating Libraries...");
        foreach (string libraryId in await GetLibraryIds(connector, ct))
        {
            using HttpResponseMessage res = await http.SendAsync(Request(HttpMethod.Post, connector, $"api/v1/libraries/{libraryId}/scan"), ct);
            if (!res.IsSuccessStatusCode)
                Log.ErrorFormat("Unable to update library {0}: {1} {2}", libraryId, res.StatusCode, res.RequestMessage?.RequestUri);
        }
    }

    public async Task<bool> TestAsync(LibraryConnector connector, CancellationToken ct)
    {
        Log.Debug("Testing...");
        using HttpResponseMessage res = await http.SendAsync(Request(HttpMethod.Get, connector, "api/v2/users/me"), ct);
        if (res.IsSuccessStatusCode)
            return true;
        Log.ErrorFormat("Unable to fetch account: {0} {1}", res.StatusCode, res.RequestMessage?.RequestUri);
        return false;
    }

    private async Task<List<string>> GetLibraryIds(LibraryConnector connector, CancellationToken ct)
    {
        Log.Debug("Getting Libraries...");
        using HttpResponseMessage res = await http.SendAsync(Request(HttpMethod.Get, connector, "api/v1/libraries"), ct);
        if (!res.IsSuccessStatusCode)
        {
            Log.Error("Unable to fetch libraries");
            return [];
        }

        JArray librariesJson = JArray.Parse(await res.Content.ReadAsStringAsync(ct));
        return librariesJson.Select(library => library.Value<string>("id")!).ToList();
    }

    private static HttpRequestMessage Request(HttpMethod method, LibraryConnector connector, string path)
    {
        HttpRequestMessage request = new(method, Utils.BuildUri(connector.BaseUrl, path));
        request.Headers.Add("X-API-Key", connector.Auth);
        return request;
    }
}
