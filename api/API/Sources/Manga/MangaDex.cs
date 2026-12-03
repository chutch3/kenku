using System.Text.RegularExpressions;
using System.Web;
using API.Schema.SeriesContext;
using API;
using API.Platform;
using API.Platform.Http;
using API.Sources;
using Newtonsoft.Json.Linq;


namespace API.Sources.Manga;

public class MangaDex : SeriesSource, API.Discovery.IDiscoveryRailProvider, IMangaDex
{
    //https://api.mangadex.org/docs/3-enumerations/#language-codes--localization
    //https://en.wikipedia.org/wiki/List_of_ISO_639_language_codes
    //https://gist.github.com/Josantonius/b455e315bc7f790d14b136d61d9ae469
    public MangaDex(KenkuSettings settings, IHttpRequester downloadClient) : base("MangaDex",
        ["en","pt","pt-br","it","de","ru","aa","ab","ae","af","ak","am","an","ar-ae","ar-bh","ar-dz","ar-eg","ar-iq","ar-jo","ar-kw","ar-lb","ar-ly","ar-ma","ar-om","ar-qa","ar-sa","ar-sy","ar-tn","ar-ye","ar","as","av","ay","az","ba","be","bg","bh","bi","bm","bn","bo","br","bs","ca","ce","ch","co","cr","cs","cu","cv","cy","da","de-at","de-ch","de-de","de-li","de-lu","div","dv","dz","ee","el","en-au","en-bz","en-ca","en-cb","en-gb","en-ie","en-jm","en-nz","en-ph","en-tt","en-us","en-za","en-zw","eo","es-ar","es-bo","es-cl","es-co","es-cr","es-do","es-ec","es-es","es-gt","es-hn","es-la","es-mx","es-ni","es-pa","es-pe","es-pr","es-py","es-sv","es-us","es-uy","es-ve","es","et","eu","fa","ff","fi","fj","fo","fr-be","fr-ca","fr-ch","fr-fr","fr-lu","fr-mc","fr","fy","ga","gd","gl","gn","gu","gv","ha","he","hi","ho","hr-ba","hr-hr","hr","ht","hu","hy","hz","ia","id","ie","ig","ii","ik","in","io","is","it-ch","it-it","iu","iw","ja","ja-ro","ji","jv","jw","ka","kg","ki","kj","kk","kl","km","kn","ko","ko-ro","kr","ks","ku","kv","kw","ky","kz","la","lb","lg","li","ln","lo","ls","lt","lu","lv","mg","mh","mi","mk","ml","mn","mo","mr","ms-bn","ms-my","ms","mt","my","na","nb","nd","ne","ng","nl-be","nl-nl","nl","nn","no","nr","ns","nv","ny","oc","oj","om","or","os","pa","pi","pl","ps","pt-pt","qu-bo","qu-ec","qu-pe","qu","rm","rn","ro","rw","sa","sb","sc","sd","se-fi","se-no","se-se","se","sg","sh","si","sk","sl","sm","sn","so","sq","sr-ba","sr-sp","sr","ss","st","su","sv-fi","sv-se","sv","sw","sx","syr","ta","te","tg","th","ti","tk","tl","tn","to","tr","ts","tt","tw","ty","ug","uk","ur","us","uz","ve","vi","vo","wa","wo","xh","yi","yo","za","zh-cn","zh-hk","zh-mo","zh-ro","zh-sg","zh-tw","zh","zu"],
        ["mangadex.org"],
        "https://mangadex.org/favicon.ico", settings)
    {
        this.downloadClient = downloadClient;
    }

    public async Task<List<MangaDexSearchResult>> SearchCandidatesAsync(string title, CancellationToken ct)
    {
        var url = $"https://api.mangadex.org/manga?title={Uri.EscapeDataString(title)}&limit=10&includes[]=author";
        using HttpResponseMessage response = await downloadClient.MakeRequest(url, RequestType.MangaDexFeed, cancellationToken: ct);
        if (!response.IsSuccessStatusCode)
            return [];

        var json = JObject.Parse(await response.Content.ReadAsStringAsync(ct));
        if (json["data"] is not JArray data)
            return [];

        var results = new List<MangaDexSearchResult>();
        foreach (var item in data)
        {
            string id = item["id"]?.ToString() ?? "";
            var attrs = item["attributes"];
            if (attrs is null) continue;

            // Pick the first English title or the first available title
            string resolvedTitle = "";
            if (attrs["title"] is JObject titleObj)
            {
                resolvedTitle = titleObj["en"]?.ToString()
                    ?? titleObj.Properties().FirstOrDefault()?.Value.ToString()
                    ?? "";
            }

            // Get author from relationships
            string? author = null;
            if (item["relationships"] is JArray rels)
            {
                var authorRel = rels.FirstOrDefault(r => r["type"]?.ToString() == "author");
                author = authorRel?["attributes"]?["name"]?.ToString();
            }

            // Get chapter count from lastChapter attribute (approximate)
            int chapterCount = 0;
            if (attrs["lastChapter"]?.ToString() is { } lastCh && int.TryParse(lastCh, out int lc))
                chapterCount = lc;

            string? aniListId = attrs["links"]?["al"]?.ToString();

            results.Add(new MangaDexSearchResult
            {
                MangaDexId = id,
                Title = resolvedTitle,
                Author = author,
                ChapterCount = chapterCount,
                AniListId = aniListId
            });
        }

        return results;
    }

    public async Task<Dictionary<string, int>> GetVolumeMapAsync(string mangaDexId, VolumeLanguages languages, CancellationToken ct)
    {
        // English tags first — they match the chapter numbering an English library actually has. Many
        // series (e.g. Dandadan) tag almost nothing in English but are fully tagged in other languages,
        // so the all-languages aggregate fills whatever English leaves out.
        var map = await FetchVolumeMapAsync(mangaDexId, "?translatedLanguage[]=en", ct);
        if (languages == VolumeLanguages.EnglishThenAll)
            foreach (var (chapter, volume) in await FetchVolumeMapAsync(mangaDexId, "", ct))
                map.TryAdd(chapter, volume);
        return map;
    }

    /// <summary>
    /// Fetches one aggregate (optionally language-filtered) and reduces it to a chapter→volume map.
    /// Where the same chapter is tagged under multiple volumes, the smallest (earliest) volume wins so
    /// the result is deterministic regardless of JSON ordering.
    /// </summary>
    private async Task<Dictionary<string, int>> FetchVolumeMapAsync(string mangaDexId, string querySuffix, CancellationToken ct)
    {
        var map = new Dictionary<string, int>();

        using HttpResponseMessage response = await downloadClient.MakeRequest(
            $"https://api.mangadex.org/manga/{mangaDexId}/aggregate{querySuffix}", RequestType.MangaDexFeed, cancellationToken: ct);
        if (!response.IsSuccessStatusCode)
            return map;

        var json = JObject.Parse(await response.Content.ReadAsStringAsync(ct));
        if (json["volumes"] is not JObject volumesObj)
            return map;

        foreach (var volProp in volumesObj.Properties())
        {
            if (volProp.Value is not JObject volEntry) continue;

            string volStr = volEntry["volume"]?.ToString() ?? "";
            if (!int.TryParse(volStr, out int volNum)) continue;

            if (volEntry["chapters"] is not JObject chaptersObj) continue;

            foreach (var chapProp in chaptersObj.Properties())
            {
                if (chapProp.Value is not JObject chapEntry) continue;
                string chapStr = chapEntry["chapter"]?.ToString() ?? "";
                if (string.IsNullOrEmpty(chapStr)) continue;

                string key = NormalizeChapterNumber(chapStr);
                if (!map.TryGetValue(key, out int existing) || volNum < existing)
                    map[key] = volNum;
            }
        }

        return map;
    }

    private static string NormalizeChapterNumber(string chapter)
    {
        var parts = chapter.Split('.');
        var normalized = parts.Select(p => int.TryParse(p, out int n) ? n.ToString() : p);
        return string.Join('.', normalized);
    }

    public IReadOnlyList<API.Discovery.DiscoveryRail> Rails =>
    [
        new("mangadex-popular", "Popular", ContentType.Manga, 20),
        new("mangadex-latest", "Latest updates", ContentType.Manga, 30),
    ];

    private const string ContentRatings =
        "contentRating%5B%5D=safe&contentRating%5B%5D=suggestive&contentRating%5B%5D=erotica&contentRating%5B%5D=pornographic";

    public async Task<List<API.Discovery.DiscoveryEntry>> GetRailAsync(string railId, CancellationToken ct)
    {
        string? order = railId switch
        {
            "mangadex-popular" => "followedCount",
            "mangadex-latest" => "latestUploadedChapter",
            _ => null,
        };
        if (order is null)
            return [];

        // Scoped to the user's download language so the rail only shows series actually readable for them.
        string requestUrl =
            $"https://api.mangadex.org/manga?limit=20&order%5B{order}%5D=desc&{ContentRatings}" +
            $"&availableTranslatedLanguage%5B%5D={Settings.DownloadLanguage}&hasAvailableChapters=true" +
            "&includes%5B%5D=cover_art&includes%5B%5D=author&includes%5B%5D=artist&includes%5B%5D=tag";

        using HttpResponseMessage result = await downloadClient.MakeRequest(requestUrl, RequestType.MangaDexFeed);
        if ((int)result.StatusCode < 200 || (int)result.StatusCode >= 300)
            return [];

        JObject jObject = JObject.Parse(await result.Content.ReadAsStringAsync());
        if (jObject.Value<string>("result") != "ok" || jObject.Value<JArray>("data") is not { } data)
            return [];

        var entries = new List<API.Discovery.DiscoveryEntry>();
        foreach (JToken item in data)
        {
            try
            {
                (Series manga, SourceId<Series> id) = ParseSeriesFromJToken(item);
                // A real mangadex.org/title URL → the add flow resolves it exactly through this connector
                // (no fuzzy title match), so the cover never swaps between discover and the library.
                entries.Add(new API.Discovery.DiscoveryEntry(manga.Name, manga.CoverUrl,
                    $"https://mangadex.org/title/{id.IdOnConnectorSite}", Name, manga.Description,
                    manga.SeriesTags.Select(t => t.Tag).ToList()));
            }
            catch (ParsingException) { /* skip a malformed entry rather than drop the whole rail */ }
        }
        return entries;
    }

    private const int Limit = 100;
    public override AcquisitionKind Kind => AcquisitionKind.ImageList;

    public override async Task<(Series, SourceId<Series>)[]> SearchSeries(string mangaSearchName)
    {
        Log.InfoFormat("Searching Obj: {0}", mangaSearchName);
        List<(Series, SourceId<Series>)> mangas = new ();

        // MangaDex hard-caps the paging offset; requesting beyond it only returns errors.
        const int maxOffset = 10000;
        int offset = 0;
        int total = int.MaxValue;
        while(offset < total && offset < maxOffset)
        {
            string requestUrl =
                $"https://api.mangadex.org/manga?limit={Limit}&offset={offset}&title={HttpUtility.UrlEncode(mangaSearchName)}" +
                $"&{ContentRatings}" +
                $"&order%5Brelevance%5D=desc&availableTranslatedLanguage%5B%5D=" + Settings.DownloadLanguage + "&includes%5B%5D=manga&includes%5B%5D=cover_art&includes%5B%5D=author&includes%5B%5D=artist&includes%5B%5D=tag";
            offset += Limit;

            using HttpResponseMessage result = await downloadClient.MakeRequest(requestUrl, RequestType.MangaDexFeed);
            if ((int)result.StatusCode < 200 || (int)result.StatusCode >= 300)
            {
                // Keep whatever earlier pages returned instead of discarding the whole search.
                Log.ErrorFormat("Request failed; returning {0} results gathered so far", mangas.Count);
                break;
            }

            string body = await result.Content.ReadAsStringAsync();
            JObject jObject = JObject.Parse(body);

            if (jObject.Value<string>("result") != "ok")
            {
                JArray? errors = jObject["errors"] as JArray;
                Log.ErrorFormat("Request failed: {0}", string.Join(',', errors?.Select(e => e.Value<string>("title")) ?? []));
                break;
            }

            // Clamp to the offset cap so a huge reported total cannot drive endless requests.
            total = Math.Min(jObject.Value<int>("total"), maxOffset);

            JArray? data = jObject.Value<JArray>("data");
            if (data is null)
            {
                Log.Error("Data was null");
                break;
            }

            mangas.AddRange(data.Select(ParseSeriesFromJToken));
        }

        Log.InfoFormat("Search {0} yielded {1} results.", mangaSearchName, mangas.Count);
        return mangas.ToArray();
    }

    private static readonly Regex GetSeriesIdFromUrl = new(@"https?:\/\/mangadex\.org\/title\/([a-z0-9-]+)\/?.*");
    public override async Task<(Series, SourceId<Series>)?> GetSeriesFromUrl(string url)
    {
        Log.InfoFormat("Getting Obj: {0}", url);
        if (!UrlMatchesConnector(url))
        {
            Log.DebugFormat("Url is not for Connector. {0}", url);
            return null;
        }

        Match match = GetSeriesIdFromUrl.Match(url);
        if (!match.Success || !match.Groups[1].Success)
        {
            Log.DebugFormat("Url is not for Connector (Could not retrieve id). {0}", url);
            return null;
        }
        string id = match.Groups[1].Value;

        return await GetSeriesFromId(id);
    }

    public override async Task<(Series, SourceId<Series>)?> GetSeriesFromId(string mangaIdOnSite)
    {
        Log.InfoFormat("Getting Obj: {0}", mangaIdOnSite);
        string requestUrl =
            $"https://api.mangadex.org/manga/{mangaIdOnSite}" +
            $"?includes%5B%5D=manga&includes%5B%5D=cover_art&includes%5B%5D=author&includes%5B%5D=artist&includes%5B%5D=tag'";

        using HttpResponseMessage result = await downloadClient.MakeRequest(requestUrl, RequestType.MangaDexFeed);
        if ((int)result.StatusCode < 200 || (int)result.StatusCode >= 300)
        {
            Log.Error("Request failed");
            return null;
        }

        string body = await result.Content.ReadAsStringAsync();
        JObject jObject = JObject.Parse(body);

        if (jObject.Value<string>("result") != "ok")
        {
            JArray? errors = jObject["errors"] as JArray;
            Log.ErrorFormat("Request failed: {0}", string.Join(',', errors?.Select(e => e.Value<string>("title")) ?? []));
            return null;
        }

        JObject? data = jObject["data"] as JObject;
        if (data is null)
        {
            Log.Error("Data was null");
            return null;
        }

        return ParseSeriesFromJToken(data);
    }

    public override async Task<(Chapter, SourceId<Chapter>)[]> GetChapters(SourceId<Series> seriesId, string? language = null)
    {
        Log.InfoFormat("Getting Chapters: {0}", seriesId.IdOnConnectorSite);
        List<(Chapter, SourceId<Chapter>)> chapters = new ();

        int offset = 0;
        int total = int.MaxValue;
        while(offset < total)
        {
            // https://api.mangadex.org/docs/redoc.html#tag/Series/operation/get-manga-id-feed
            string requestUrl =
                $"https://api.mangadex.org/manga/{seriesId.IdOnConnectorSite}/feed?limit={Limit}&offset={offset}&" +
                $"translatedLanguage%5B%5D={language}&" +
                $"{ContentRatings}&" +
                $"includeFutureUpdates=0&includes%5B%5D=scanlation_group&" +
                $"includeEmptyPages=0"; // remove entries with no available pages e.g. externally hosted chapters
            offset += Limit;

            using HttpResponseMessage result = await downloadClient.MakeRequest(requestUrl, RequestType.MangaDexFeed);
            if ((int)result.StatusCode < 200 || (int)result.StatusCode >= 300)
            {
                Log.ErrorFormat("Request failed; returning {0} chapters gathered so far", chapters.Count);
                break;
            }

            string body = await result.Content.ReadAsStringAsync();
            JObject jObject = JObject.Parse(body);

            if (jObject.Value<string>("result") != "ok")
            {
                JArray? errors = jObject["errors"] as JArray;
                Log.ErrorFormat("Request failed: {0}", string.Join(',', errors?.Select(e => e.Value<string>("title")) ?? []));
                break;
            }

            total = jObject.Value<int>("total");

            JArray? data = jObject.Value<JArray>("data");
            if (data is null)
            {
                Log.Error("Data was null");
                break;
            }

            chapters.AddRange(data.Select(d => ParseChapterFromJToken(seriesId, d)));
        }

        Log.InfoFormat("Request for chapters for {0} yielded {1} results.", seriesId.Obj.Name, chapters.Count);
        return chapters.ToArray();
    }

    private static readonly Regex GetChapterIdFromUrl = new(@"https?:\/\/mangadex\.org\/chapter\/([a-z0-9-]+)\/?.*");
    internal override async Task<string[]> GetChapterImageUrls(SourceId<Chapter> chapterId)
    {
        Log.InfoFormat("Getting Chapter Image-Urls: {0}", chapterId.Obj);
        if (chapterId.WebsiteUrl is null || !UrlMatchesConnector(chapterId.WebsiteUrl))
        {
            Log.DebugFormat("Url is not for Connector. {0}", chapterId.WebsiteUrl);
            return [];
        }

        Match match = GetChapterIdFromUrl.Match(chapterId.WebsiteUrl);
        if (!match.Success || !match.Groups[1].Success)
        {
            Log.DebugFormat("Url is not for Connector (Could not retrieve id). {0}", chapterId.WebsiteUrl);
            return [];
        }

        string id = match.Groups[1].Value;
        string requestUrl = $"https://api.mangadex.org/at-home/server/{id}";

        using HttpResponseMessage result = await downloadClient.MakeRequest(requestUrl, RequestType.Default);
        if ((int)result.StatusCode < 200 || (int)result.StatusCode >= 300)
        {
            Log.Error("Request failed");
            return [];
        }

        string body = await result.Content.ReadAsStringAsync();
        JObject jObject = JObject.Parse(body);

        if (jObject.Value<string>("result") != "ok")
        {
            JArray? errors = jObject["errors"] as JArray;
            Log.ErrorFormat("Request failed: {0}", string.Join(',', errors?.Select(e => e.Value<string>("title")) ?? []));
            return [];
        }

        string? baseUrl = jObject.Value<string>("baseUrl");
        JToken? chapterToken = jObject["chapter"];
        string? hash = chapterToken?.Value<string>("hash");
        JArray? data = chapterToken?["data"] as JArray;

        if (baseUrl is null || hash is null || data is null)
        {
            Log.Error("Data was null");
            return [];
        }

        IEnumerable<string> urls = data.Select(t => $"{baseUrl}/data/{hash}/{t.Value<string>()}");

        return urls.ToArray();
    }

    private (Series manga, SourceId<Series> id) ParseSeriesFromJToken(JToken jToken)
    {
        string? id = jToken.Value<string>("id");
        if(id is null || jToken["attributes"] is not JObject attributes)
            throw new ParsingException("jToken was not in expected format");

        string? name = attributes["title"]?.Value<string>("en") ?? attributes["title"]?.First?.First?.Value<string>();
        string description = attributes["description"]?.Value<string>("en")??attributes["description"]?.First?.First?.Value<string>()??"";
        string? status = attributes["status"]?.Value<string>();
        uint? year = attributes["year"]?.Value<uint?>();
        string? originalLanguage = attributes["originalLanguage"]?.Value<string>();
        JArray? altTitlesJArray = attributes.TryGetValue("altTitles", out JToken? altTitlesArray) ? altTitlesArray as JArray : null;
        JArray? tagsJArray = attributes.TryGetValue("tags", out JToken? tagsArray) ? tagsArray as JArray : null;
        JArray? relationships = jToken["relationships"] as JArray;
        if (name is null || status is null || relationships is null)
            throw new ParsingException("jToken was not in expected format");

        string? coverFileName = relationships.FirstOrDefault(r => r["type"]?.Value<string>() == "cover_art")?["attributes"]?.Value<string>("fileName");
        if(coverFileName is null)
            throw new ParsingException("jToken was not in expected format");

        List<Link> links = attributes["links"]?
            .ToObject<Dictionary<string,string>>()?
            .Select(kv =>
            {
                //https://api.mangadex.org/docs/3-enumerations/#manga-links-data
                string url = kv.Key switch
                {
                    "al" => $"https://anilist.co/manga/{kv.Value}",
                    "ap" => $"https://www.anime-planet.com/manga/{kv.Value}",
                    "bw" => $"https://bookwalker.jp/{kv.Value}",
                    "mu" => $"https://www.mangaupdates.com/series.html?id={kv.Value}",
                    "nu" => $"https://www.novelupdates.com/series/{kv.Value}",
                    "mal" => $"https://myanimelist.net/manga/{kv.Value}",
                    _ => kv.Value
                };
                string key = kv.Key switch
                {
                    "al" => "AniList",
                    "ap" => "Anime Planet",
                    "bw" => "BookWalker",
                    "mu" => "Obj Updates",
                    "nu" => "Novel Updates",
                    "kt" => "Kitsu.io",
                    "amz" => "Amazon",
                    "ebj" => "eBookJapan",
                    "mal" => "MyAnimeList",
                    "cdj" => "CDJapan",
                    _ => kv.Key
                };
                return new Link(key, url);
            }).ToList()??[];

        List<AltTitle> altTitles = altTitlesJArray?
            .Select(t =>
            {
                JObject? j = t as JObject;
                JProperty? p = j?.Properties().First();
                if (p is null)
                    return null;
                return new AltTitle(p.Name, p.Value.ToString());
            }).Where(x => x is not null).Cast<AltTitle>().ToList()??[];

        List<SeriesTag> tags = tagsJArray?
            .Where(t => t.Value<string>("type") == "tag")
            .Select(t => t["attributes"]?["name"]?.Value<string>("en")??t["attributes"]?["name"]?.First?.First?.Value<string>())
            .Select(str => str is not null ? new SeriesTag(str) : null)
            .Where(x => x is not null).Cast<SeriesTag>().ToList()??[];

        List<Author> authors = relationships
            .Where(r => r["type"]?.Value<string>() == "author")
            .Select(t => t["attributes"]?.Value<string>("name"))
            .Select(str => str is not null ? new Author(str) : null)
            .Where(x => x is not null).Cast<Author>().ToList();


        SeriesReleaseStatus releaseStatus = status switch
        {
            "completed" => SeriesReleaseStatus.Completed,
            "ongoing" => SeriesReleaseStatus.Continuing,
            "cancelled" => SeriesReleaseStatus.Cancelled,
            "hiatus" => SeriesReleaseStatus.OnHiatus,
            _ => SeriesReleaseStatus.Unreleased
        };
        string websiteUrl = $"https://mangadex.org/title/{id}";
        string coverUrl = $"https://uploads.mangadex.org/covers/{id}/{coverFileName}";

        Series manga = new (name, description, coverUrl, releaseStatus, authors, tags, links,altTitles,
            null, 0f, year, originalLanguage);
        SourceId<Series> mcId = new (manga, this, id, websiteUrl);
        manga.SourceIds.Add(mcId);
        return (manga, mcId);
    }

    private (Chapter chapter, SourceId<Chapter> id) ParseChapterFromJToken(SourceId<Series> mcIdSeries, JToken jToken)
    {
        string? id = jToken.Value<string>("id");
        JToken? attributes = jToken["attributes"];
        string? chapterStr = attributes?.Value<string>("chapter") ?? "0";
        string? volumeStr = attributes?.Value<string>("volume");
        int? volumeNumber = null;
        string? title = attributes?.Value<string>("title");
        string? language = attributes?.Value<string>("translatedLanguage");

        if(id is null || chapterStr is null)
            throw new ParsingException("jToken was not in expected format");
        if(!string.IsNullOrWhiteSpace(volumeStr) && int.TryParse(volumeStr, out int parsedVol))
            volumeNumber = parsedVol;

        // The scanlation group distinguishes uploads of the same chapter number so the user can pick one.
        string? scanGroup = (jToken["relationships"] as JArray)
            ?.FirstOrDefault(r => r.Value<string>("type") == "scanlation_group")
            ?["attributes"]?.Value<string>("name");

        string websiteUrl = $"https://mangadex.org/chapter/{id}";
        Chapter chapter = new (mcIdSeries.Obj, chapterStr, volumeNumber, title);
        SourceId<Chapter> mcId = new(chapter, this, id, websiteUrl, scanGroup: scanGroup, language: language);
        chapter.SourceIds.Add(mcId);
        return (chapter, mcId);
    }
}
