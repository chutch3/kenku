using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using log4net;
using Newtonsoft.Json.Linq;
using API.Discovery;

namespace API.Sources.AniList;

/// <summary>
/// AniList's public GraphQL endpoint — manga shelves, no API key. The edge client owns the HTTP;
/// everything above it depends on <see cref="IAniListClient"/>.
/// </summary>
public class AniListClient(HttpClient http) : IAniListClient
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(AniListClient));

    private const string Endpoint = "https://graphql.anilist.co";
    private const string ListQuery =
        "query($perPage:Int,$sort:[MediaSort],$genre:String,$startDateGreater:FuzzyDateInt)" +
        "{Page(perPage:$perPage){media(type:MANGA,sort:$sort,isAdult:false,genre:$genre,startDate_greater:$startDateGreater)" +
        "{title{romaji english}coverImage{large}siteUrl description(asHtml:false) genres}}}";


    private const string SearchQuery = """
        query ($search: String) {
          Page(page: 1, perPage: 10) {
            media(search: $search, type: MANGA, format_not_in: [NOVEL, ONE_SHOT]) {
              id
              title { romaji english }
              staff(sort: RELEVANCE, page: 1, perPage: 1) {
                nodes { name { full } }
              }
              chapters
              volumes
            }
          }
        }
        """;

    public async Task<List<DiscoveryEntry>> GetMangaListAsync(AniListShelf shelf, int limit, CancellationToken ct)
    {
        using HttpResponseMessage response = await http.PostAsync(Endpoint,
            new StringContent(BuildRequestBody(shelf, limit), Encoding.UTF8, "application/json"), ct);
        response.EnsureSuccessStatusCode();
        return ParseMedia(await response.Content.ReadAsStringAsync(ct));
    }

    public static string BuildRequestBody(AniListShelf shelf, int limit)
    {
        // Unset filters are left out of the variables entirely: GraphQL treats an unprovided
        // nullable variable as "argument not supplied", while an explicit null would filter on it.
        var variables = new Dictionary<string, object> { ["perPage"] = limit, ["sort"] = new[] { shelf.Sort } };
        if (shelf.Genre is not null) variables["genre"] = shelf.Genre;
        // FuzzyDateInt is YYYYMMDD; YYYY0000 matches anything from that year on.
        if (shelf.MinStartYear is { } year) variables["startDateGreater"] = year * 10000;
        return JsonSerializer.Serialize(new { query = ListQuery, variables });
    }

    public static List<DiscoveryEntry> ParseMedia(string json)
    {
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement media = doc.RootElement.GetProperty("data").GetProperty("Page").GetProperty("media");
        var entries = new List<DiscoveryEntry>();
        foreach (JsonElement m in media.EnumerateArray())
        {
            JsonElement title = m.GetProperty("title");
            string? english = title.GetProperty("english").GetString();
            string name = string.IsNullOrEmpty(english) ? title.GetProperty("romaji").GetString() ?? "" : english;
            string? description = m.GetProperty("description").ValueKind == JsonValueKind.String
                ? m.GetProperty("description").GetString() : null;
            List<string>? genres = m.TryGetProperty("genres", out JsonElement g) && g.ValueKind == JsonValueKind.Array
                ? g.EnumerateArray().Select(x => x.GetString()).OfType<string>().ToList()
                : null;
            entries.Add(new DiscoveryEntry(
                name,
                m.GetProperty("coverImage").GetProperty("large").GetString() ?? "",
                m.GetProperty("siteUrl").GetString() ?? "",
                "AniList",
                description is null ? null : StripHtml(description),
                genres));
        }
        return entries;
    }

    private static readonly Regex HtmlTagRx = new("<[^>]+>", RegexOptions.Compiled);
    private static string StripHtml(string html) =>
        Regex.Replace(HtmlTagRx.Replace(html, " "), @"\s+", " ").Trim();

    public async Task<List<AniListSearchResult>> SearchAsync(string title, CancellationToken cancellationToken = default)
    {
        var payload = new JObject
        {
            ["query"] = SearchQuery,
            ["variables"] = new JObject { ["search"] = title }
        };

        HttpResponseMessage response;
        try
        {
            var content = new StringContent(payload.ToString(), System.Text.Encoding.UTF8, "application/json");
            response = await http.PostAsync(Endpoint, content, cancellationToken);
        }
        catch (Exception ex)
        {
            Log.Error("AniList HTTP request failed", ex);
            return [];
        }

        if (!response.IsSuccessStatusCode)
        {
            Log.WarnFormat("AniList returned HTTP {0}", response.StatusCode);
            return [];
        }

        string body;
        try
        {
            body = await response.Content.ReadAsStringAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            Log.Error("Failed to read AniList response body", ex);
            return [];
        }

        JObject json;
        try
        {
            json = JObject.Parse(body);
        }
        catch (Exception ex)
        {
            Log.Error("Failed to parse AniList JSON response", ex);
            return [];
        }

        if (json["data"]?["Page"]?["media"] is not JArray media)
            return [];

        var results = new List<AniListSearchResult>();
        foreach (var item in media)
        {
            int id = item["id"]?.Value<int>() ?? 0;

            var titleObj = item["title"];
            string resolvedTitle = titleObj?["english"]?.Value<string>()
                ?? titleObj?["romaji"]?.Value<string>()
                ?? "";

            string? author = null;
            if (item["staff"]?["nodes"] is JArray nodes && nodes.Count > 0)
                author = nodes[0]["name"]?["full"]?.Value<string>();

            int? chapterCount = item["chapters"]?.Type == JTokenType.Integer
                ? item["chapters"]!.Value<int>()
                : null;

            int? volumeCount = item["volumes"]?.Type == JTokenType.Integer
                ? item["volumes"]!.Value<int>()
                : null;

            results.Add(new AniListSearchResult
            {
                AniListId = id,
                Title = resolvedTitle,
                Author = author,
                ChapterCount = chapterCount,
                VolumeCount = volumeCount
            });
        }

        return results;
    }
}
