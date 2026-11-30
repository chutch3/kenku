using System.Net.Http.Headers;
using System.Net.Http.Json;
using API.Exceptions;
using API.Schema.LibraryContext.LibraryConnectors;
using log4net;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace API.LibraryServers;

/// <summary>Kavita: the connector's API key is exchanged for a JWT, sent as a bearer token on each call.</summary>
public class KavitaClient(HttpClient http) : ILibraryServerClient
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(KavitaClient));

    public LibraryType Type => LibraryType.Kavita;

    public async Task ScanLibrariesAsync(LibraryConnector connector, CancellationToken ct)
    {
        Log.Debug("Updating Libraries...");
        string token = await TokenAsync(connector, ct);
        List<int> ids = await GetLibraries(connector, token, ct);
        JObject requestData = new() { { "ids", JsonConvert.SerializeObject(ids) } };

        using HttpRequestMessage scan = Request(HttpMethod.Post, connector, "/api/Library/scan-multiple", token);
        scan.Content = JsonContent.Create(requestData);
        using HttpResponseMessage _ = await http.SendAsync(scan, ct);
    }

    public async Task<bool> TestAsync(LibraryConnector connector, CancellationToken ct)
    {
        Log.Debug("Testing...");
        try
        {
            string token = await TokenAsync(connector, ct);
            using HttpResponseMessage response = await http.SendAsync(Request(HttpMethod.Get, connector, "/api/Account", token), ct);
            if (response.IsSuccessStatusCode)
                return true;
            Log.Error("Unable to fetch account");
            return false;
        }
        catch (ParsingException e)
        {
            Log.Error(e.Message);
            return false;
        }
    }

    private async Task<List<int>> GetLibraries(LibraryConnector connector, string token, CancellationToken ct)
    {
        Log.Debug("Getting Libraries...");
        using HttpResponseMessage response = await http.SendAsync(Request(HttpMethod.Get, connector, "/api/Library/libraries", token), ct);
        if (!response.IsSuccessStatusCode)
        {
            Log.Error("Unable to fetch libraries");
            return [];
        }

        JArray librariesJson = JArray.Parse(await response.Content.ReadAsStringAsync(ct));
        return librariesJson.SelectTokens("id").Values<int>().ToList();
    }

    /// <exception cref="ParsingException">The server could not be reached or did not return a token.</exception>
    private async Task<string> TokenAsync(LibraryConnector connector, CancellationToken ct)
    {
        Log.Debug("Getting Token...");
        using HttpRequestMessage request = Request(HttpMethod.Post, connector,
            $"/api/Plugin/authenticate?apiKey={connector.Auth}&pluginName=Kenku", null);
        using HttpResponseMessage response = await http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
            throw new ParsingException("Could not connect to the Library instance");

        if (JObject.Parse(await response.Content.ReadAsStringAsync(ct)) is not { } data)
            throw new ParsingException("Could not parse the response");

        return data.TryGetValue("token", out JToken? token) ? token.Value<string>()! : throw new ParsingException("Could not parse the response");
    }

    private static HttpRequestMessage Request(HttpMethod method, LibraryConnector connector, string path, string? token)
    {
        HttpRequestMessage request = new(method, Utils.BuildUri(connector.BaseUrl, path));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }
}
