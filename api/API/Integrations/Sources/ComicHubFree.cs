using System.Text.RegularExpressions;
using System.Web;
using SixLabors.ImageSharp;
using API.Schema.SeriesContext;
using API;
using API.Catalog.Sources;
using API.Downloads;
using API.Platform.Http;
using HtmlAgilityPack;

namespace API.Integrations.Sources;

/// <summary>
/// ComicHubFree as a comic page-reader source: issues are chapters, each issue's pages are scraped
/// from the site's "/all" reading view and packaged into a .cbz by the ImageList path — the same
/// model as the manga scrapers, pointed at western comics. Complements GetComics with per-issue
/// granularity for back-catalogue runs that only exist there as packs.
/// </summary>
public class ComicHubFree : SeriesSource, API.Discovery.IDiscoveryRailProvider
{
    // The issue list paginates at 50 rows; 20 pages bounds a sync at 1000 issues.
    private const int MaxListPages = 20;

    private static readonly Regex SeriesUrlRx = new(@"https?://(?:www\.)?comichubfree\.com/comic/(?<slug>[^/?#]+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex IssueNumberRx = new(@"issue-0*(\d+(?:\.\d+)?)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex PageTitleRx = new(@"^Read\s+(?<name>.+?)\s+(?:Comics\s+)?Online for Free$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex ReleasedRx = new(@"Released:\s*(\d{4})", RegexOptions.Compiled);
    private static readonly Regex PageFileRx = new(@"/(?<page>\d+)(?<ext>\.[A-Za-z]+)$", RegexOptions.Compiled);
    // A padded URL only holds the placeholder if something fetched it first without a Referer, so one usually
    // suffices; a few more cover that without retrying a page forever.
    private const int MaxPaddedRefetches = 3;
    private const int PlaceholderWidth = 80, PlaceholderHeight = 104;

    public ComicHubFree(KenkuSettings settings, IHttpRequester downloadClient)
        : base("ComicHubFree", ["en"], ["comichubfree.com"], "https://comichubfree.com/images/site/logo.png", settings)
    {
        this.downloadClient = downloadClient;
    }

    public override AcquisitionKind Kind => AcquisitionKind.ImageList;

    public override ContentType ContentType => ContentType.Comic;

    public IReadOnlyList<API.Discovery.DiscoveryRail> Rails =>
        [new("comichub-popular", "Popular comics", ContentType.Comic, 110)];

    /// <summary>The site's "/popular-comic" browse listing reuses the same cartoon-box cards as search,
    /// so a second comic source joins the Comics section with no new parsing. Each card's comic URL
    /// resolves cleanly back through this connector at add time.</summary>
    public async Task<List<API.Discovery.DiscoveryEntry>> GetRailAsync(string railId, CancellationToken ct)
    {
        if (railId != "comichub-popular")
            return [];

        HtmlDocument doc = await FetchDocument("https://comichubfree.com/popular-comic");
        HtmlNodeCollection? cards = doc.DocumentNode.SelectNodes("//div[contains(@class, 'cartoon-box')]");
        if (cards is null)
            return [];
        return ParseCards(cards)
            .Select(c => new API.Discovery.DiscoveryEntry(c.Name, c.CoverUrl, SeriesUrl(c.Slug), Name, null))
            .ToList();
    }

    public override async Task<(Series, SourceId<Series>)[]> SearchSeries(string mangaSearchName)
    {
        string requestUrl = $"https://comichubfree.com/search-comic?key={HttpUtility.UrlEncode(mangaSearchName)}";
        HtmlDocument doc = await FetchDocument(requestUrl);

        HtmlNodeCollection? cards = doc.DocumentNode.SelectNodes("//div[contains(@class, 'cartoon-box')]");
        if (cards is null)
            throw new HttpRequestException($"ComicHubFree search page {requestUrl} has no result cards — the selectors may have drifted or an error page was served.");

        var results = ParseCards(cards).Select(c => BuildSeries(c.Name, c.Slug, c.CoverUrl, c.Year)).ToArray();
        Log.InfoFormat("Search '{0}' yielded {1} results.", mangaSearchName, results.Length);
        return results;
    }

    /// <summary>The cartoon-box card shape shared by search and the popular-browse listing: an h3 link
    /// (the no-results card has none — skipped), a lazyloaded cover, and an optional release year.</summary>
    private static IEnumerable<(string Name, string Slug, string CoverUrl, uint? Year)> ParseCards(HtmlNodeCollection cards)
    {
        foreach (HtmlNode card in cards)
        {
            HtmlNode? link = card.SelectSingleNode(".//h3/a");
            if (link is null)
                continue;
            Match urlMatch = SeriesUrlRx.Match(link.GetAttributeValue("href", ""));
            if (!urlMatch.Success)
                continue;

            string name = HtmlEntity.DeEntitize(link.InnerText).Trim();
            string coverUrl = LazyImageUrl(card.SelectSingleNode(".//a[contains(@class, 'image')]//img"));
            Match released = ReleasedRx.Match(HtmlEntity.DeEntitize(card.InnerText));
            uint? year = released.Success ? uint.Parse(released.Groups[1].Value) : null;
            yield return (name, urlMatch.Groups["slug"].Value, coverUrl, year);
        }
    }

    public override async Task<(Series, SourceId<Series>)?> GetSeriesFromUrl(string url)
    {
        Match match = SeriesUrlRx.Match(url);
        return match.Success ? await GetSeriesFromId(match.Groups["slug"].Value) : null;
    }

    public override async Task<(Series, SourceId<Series>)?> GetSeriesFromId(string mangaIdOnSite)
    {
        HtmlDocument doc = await FetchDocument(SeriesUrl(mangaIdOnSite), RequestType.SeriesInfo);

        HtmlNode? titleNode = doc.DocumentNode.SelectSingleNode("//span[contains(@class, 'title-1')]");
        if (titleNode is null)
            return null;
        string heading = HtmlEntity.DeEntitize(titleNode.InnerText).Trim();
        Match title = PageTitleRx.Match(heading);
        string name = title.Success ? title.Groups["name"].Value : heading;

        // og:image is a site-wide share image, not the series cover.
        string coverUrl = LazyImageUrl(doc.DocumentNode.SelectSingleNode("//div[contains(@class, 'movie-image')]//img"));
        return BuildSeries(name, mangaIdOnSite, coverUrl, null);
    }

    public override async Task<(Chapter, SourceId<Chapter>)[]> GetChapters(SourceId<Series> seriesId, string? language = null)
    {
        string slug = seriesId.IdOnConnectorSite;
        var chapters = new List<(Chapter, SourceId<Chapter>)>();
        var seen = new HashSet<string>();
        for (int page = 1; page <= MaxListPages; page++)
        {
            string url = page == 1 ? SeriesUrl(slug) : $"{SeriesUrl(slug)}?page={page}";
            HtmlDocument doc = await FetchDocument(url);

            HtmlNode? episodeList = doc.DocumentNode.SelectSingleNode("//div[contains(@class, 'episode-list')]");
            if (episodeList is null)
                throw new HttpRequestException($"ComicHubFree series page {url} has no episode list — the selectors may have drifted or an error page was served.");

            foreach (HtmlNode link in episodeList.SelectNodes(".//a[@href]") ?? Enumerable.Empty<HtmlNode>())
            {
                string href = link.GetAttributeValue("href", "");
                Match issue = IssueNumberRx.Match(href);
                if (!issue.Success)
                {
                    Log.WarnFormat("Skipping issue without a parseable number: {0}", href);
                    continue;
                }
                string number = issue.Groups[1].Value;
                if (!seen.Add(number))
                    continue;

                var chapter = new Chapter(seriesId.Obj, number, null, HtmlEntity.DeEntitize(link.InnerText).Trim());
                // Scope the id to the series: issue numbers repeat across comics, and the SourceId key is
                // derived from (connector, idOnConnectorSite) only — an unscoped "issue-N" collides with
                // every other ComicHubFree comic's issue N and the second series' save fails.
                var chId = new SourceId<Chapter>(chapter, this, $"{slug}/issue-{number}", href, seriesId.UseForDownload);
                chapter.SourceIds.Add(chId);
                chapters.Add((chapter, chId));
            }

            if (doc.DocumentNode.SelectSingleNode($"//ul[contains(@class, 'pagination')]//a[contains(@href, 'page={page + 1}')]") is null)
                break;
        }
        Log.InfoFormat("Found {0} chapters for {1}", chapters.Count, seriesId.Obj.Name);
        return chapters.OrderBy(c => c.Item1, new Chapter.ChapterComparer()).ToArray();
    }

    // comichubfree serves a page image only to a request whose Referer is on comichubfree.com; anything else gets an
    // 80x104 placeholder, and its Cloudflare edge keeps whatever a URL's first request got, so one referer-less fetch
    // pins the placeholder to that URL. The origin also serves a page for a zero-padded number, which the edge caches
    // separately, so a page whose URL holds the placeholder is fetched again under padded URLs.
    public override async Task<Stream?> DownloadImage(string imageUrl, CancellationToken ct)
    {
        string referer = ReaderPageOf(imageUrl);
        byte[]? placeholder = null;
        foreach (string url in WithZeroPaddedPage(imageUrl).Take(1 + MaxPaddedRefetches))
        {
            using HttpResponseMessage response = await downloadClient.MakeRequest(url, RequestType.SeriesImage, referer, ct);
            if (!response.IsSuccessStatusCode)
                break;
            byte[] bytes = await response.Content.ReadAsByteArrayAsync(ct);
            if (!IsPlaceholder(bytes))
            {
                if (placeholder is not null)
                    Log.InfoFormat("Got {0} past its cached placeholder via {1}.", imageUrl, url);
                return new MemoryStream(bytes);
            }
            placeholder = bytes;
        }
        if (placeholder is null)
            return null;
        // The placeholder goes back so the acquirer's missing-page check reports the page.
        Log.WarnFormat("{0} is still the cached placeholder; no zero-padded URL got past it.", imageUrl);
        return new MemoryStream(placeholder);
    }

    private static bool IsPlaceholder(byte[] bytes)
    {
        try
        {
            ImageInfo info = Image.Identify(bytes);
            return info.Width == PlaceholderWidth && info.Height == PlaceholderHeight;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>A page image URL is <c>.../{slug}/issue-N/{id}/{page}.jpg</c>; its reader page (the Referer) is that URL
    /// with the trailing <c>/{id}/{page}.jpg</c> removed.</summary>
    private static string ReaderPageOf(string imageUrl)
    {
        int page = imageUrl.LastIndexOf('/');
        int id = page > 0 ? imageUrl.LastIndexOf('/', page - 1) : -1;
        return id > 0 ? imageUrl[..id] : imageUrl;
    }

    /// <summary>The image URL, then the same page with one, two, three… leading zeros on its number.</summary>
    private static IEnumerable<string> WithZeroPaddedPage(string imageUrl)
    {
        yield return imageUrl;
        Match match = PageFileRx.Match(imageUrl);
        if (!match.Success)
            yield break;
        string folder = imageUrl[..match.Index];
        for (string zeros = "0"; ; zeros += "0")
            yield return $"{folder}/{zeros}{match.Groups["page"].Value}{match.Groups["ext"].Value}";
    }

    internal override async Task<string[]> GetChapterImageUrls(SourceId<Chapter> chapterId)
    {
        if (chapterId.WebsiteUrl is null)
        {
            Log.ErrorFormat("Chapter {0} has no issue URL.", chapterId);
            return [];
        }

        // The per-page reading view shows one image at a time; the "/all" view lists every page.
        string url = $"{chapterId.WebsiteUrl.TrimEnd('/')}/all";
        HtmlDocument doc = await FetchDocument(url);

        string[] imageUrls = (doc.DocumentNode.SelectNodes("//img[contains(@class, 'chapter_img')]") ?? Enumerable.Empty<HtmlNode>())
            .Select(LazyImageUrl)
            .Where(u => u.Length > 0)
            .ToArray();
        if (imageUrls.Length == 0)
            Log.WarnFormat("No page images found on {0}", url);
        return imageUrls;
    }

    /// <summary>Lazyloaded images keep a base64 placeholder in src and the real URL in data-src.</summary>
    private static string LazyImageUrl(HtmlNode? img)
    {
        if (img is null)
            return "";
        string dataSrc = img.GetAttributeValue("data-src", "");
        if (dataSrc.Length > 0)
            return dataSrc;
        string src = img.GetAttributeValue("src", "");
        return src.StartsWith("data:") ? "" : src;
    }

    private static string SeriesUrl(string slug) => $"https://comichubfree.com/comic/{slug}";

    private async Task<HtmlDocument> FetchDocument(string url, RequestType requestType = RequestType.Default)
    {
        using HttpResponseMessage response = await downloadClient.MakeRequest(url, requestType);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"ComicHubFree request failed: HTTP {(int)response.StatusCode} for {url}");
        HtmlDocument doc = new();
        doc.LoadHtml(await response.Content.ReadAsStringAsync());
        return doc;
    }

    private (Series, SourceId<Series>) BuildSeries(string name, string slug, string coverUrl, uint? year)
    {
        var series = new Series(
            name, "", coverUrl, SeriesReleaseStatus.Continuing,
            [], [], [], [],
            year: year,
            originalLanguage: "en");
        var id = new SourceId<Series>(series, this, slug, SeriesUrl(slug));
        series.SourceIds.Add(id);
        return (series, id);
    }
}
