using System.Net;
using System.Text;
using API.Schema.SeriesContext;
using API;
using API.Platform.Http;
using API.Sources;
using API.Sources.Manga;
using Moq;
using Xunit;

namespace API.Tests.Unit.Sources.Manga;

public class MangaDexTests
{
    private static KenkuSettings CreateSettings() => new KenkuSettings();
    private static RateLimitHandler CreateRateLimitHandler() => new RateLimitHandler(CreateSettings());

    private static Mock<IHttpRequester> CreateMockClient(string responseContent, HttpStatusCode statusCode = HttpStatusCode.OK)
    {
        var mockClient = new Mock<IHttpRequester>();
        var response = new HttpResponseMessage(statusCode)
        {
            Content = new StringContent(responseContent, Encoding.UTF8, "application/json")
        };
        mockClient
            .Setup(c => c.MakeRequest(It.IsAny<string>(), It.IsAny<RequestType>(), It.IsAny<string>(), It.IsAny<CancellationToken?>()))
            .ReturnsAsync(response);
        return mockClient;
    }

    private static SourceId<Series> CreateDummySeries(SeriesSource connector)
    {
        var manga = new Series("Test Series", "Desc", "url", SeriesReleaseStatus.Continuing, [], [], [], []);
        return new SourceId<Series>(manga, connector, "test-id", "https://example.com/test");
    }

    [Theory]
    [InlineData("1", 1)]
    [InlineData("2", 2)]
    [InlineData("10", 10)]
    public async Task GetChapters_ParsesNumericVolumeCorrectly(string volumeStr, int expectedVolume)
    {
        var json = $$"""
        {
            "result": "ok",
            "data": [
                {
                    "id": "chap-1",
                    "attributes": {
                        "chapter": "1",
                        "volume": "{{volumeStr}}",
                        "title": "Test Chapter"
                    }
                }
            ]
        }
        """;

        var settings = CreateSettings();
        var mangaDex = new MangaDex(settings, CreateMockClient(json).Object);

        var seriesId = CreateDummySeries(mangaDex);
        var chapters = await mangaDex.GetChapters(seriesId);

        Assert.Single(chapters);
        Assert.Equal(expectedVolume, chapters[0].Item1.VolumeNumber);
    }

    [Theory]
    [InlineData("")]
    [InlineData("none")]
    [InlineData("null")]
    public async Task GetChapters_HandlesNonNumericVolumeGracefully(string volumeStr)
    {
        var json = $$"""
        {
            "result": "ok",
            "data": [
                {
                    "id": "chap-1",
                    "attributes": {
                        "chapter": "1",
                        "volume": "{{volumeStr}}",
                        "title": "Test Chapter"
                    }
                }
            ]
        }
        """;

        var settings = CreateSettings();
        var mangaDex = new MangaDex(settings, CreateMockClient(json).Object);

        var seriesId = CreateDummySeries(mangaDex);
        
        var chapters = await mangaDex.GetChapters(seriesId);

        Assert.Single(chapters);
        Assert.Null(chapters[0].Item1.VolumeNumber);
    }

    [Fact]
    public async Task GetChapters_RequestsScanlationGroupRelationship()
    {
        // The chooser distinguishes uploads by scan group, so the feed must embed that relationship —
        // otherwise MangaDex returns no group attributes and every upload is unlabelled.
        var json = "{\"result\":\"ok\",\"total\":0,\"data\":[]}";
        string capturedUrl = "";
        var mock = new Mock<IHttpRequester>();
        mock
            .Setup(c => c.MakeRequest(It.IsAny<string>(), It.IsAny<RequestType>(), It.IsAny<string>(), It.IsAny<CancellationToken?>()))
            .ReturnsAsync(() => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            })
            .Callback<string, RequestType, string, CancellationToken?>((url, _, _, _) => capturedUrl = url);

        var mangaDex = new MangaDex(CreateSettings(), mock.Object);
        await mangaDex.GetChapters(CreateDummySeries(mangaDex));

        Assert.Contains("includes%5B%5D=scanlation_group", capturedUrl);
    }

    [Fact]
    public async Task GetChapters_CapturesScanlationGroupAndLanguage()
    {
        var json = """
        {
            "result": "ok",
            "total": 1,
            "data": [
                {
                    "id": "chap-1",
                    "attributes": { "chapter": "384", "volume": "44", "title": "T", "translatedLanguage": "en" },
                    "relationships": [
                        { "id": "g1", "type": "scanlation_group", "attributes": { "name": "Cool Scans" } }
                    ]
                }
            ]
        }
        """;

        var mangaDex = new MangaDex(CreateSettings(), CreateMockClient(json).Object);
        var chapters = await mangaDex.GetChapters(CreateDummySeries(mangaDex));

        Assert.Single(chapters);
        Assert.Equal("Cool Scans", chapters[0].Item2.ScanGroup);
        Assert.Equal("en", chapters[0].Item2.Language);
    }

    [Fact]
    public async Task GetChapters_LeavesScanGroupNull_WhenNoGroupRelationship()
    {
        var json = """
        {
            "result": "ok",
            "total": 1,
            "data": [
                {
                    "id": "chap-1",
                    "attributes": { "chapter": "1", "volume": "1", "title": "T", "translatedLanguage": "en" },
                    "relationships": []
                }
            ]
        }
        """;

        var mangaDex = new MangaDex(CreateSettings(), CreateMockClient(json).Object);
        var chapters = await mangaDex.GetChapters(CreateDummySeries(mangaDex));

        Assert.Single(chapters);
        Assert.Null(chapters[0].Item2.ScanGroup);
        Assert.Equal("en", chapters[0].Item2.Language);
    }

    [Fact]
    public async Task SearchManga_IncludesDownloadLanguageInQuery()
    {
        var json = "{\"result\":\"ok\",\"data\":[]}";
        var settings = CreateSettings();
        settings.DownloadLanguage = "fr";

        var mockClient = new Mock<IHttpRequester>();
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        string capturedUrl = "";
        mockClient
            .Setup(c => c.MakeRequest(It.IsAny<string>(), It.IsAny<RequestType>(), It.IsAny<string>(), It.IsAny<CancellationToken?>()))
            .ReturnsAsync(response)
            .Callback<string, RequestType, string, CancellationToken?>((url, _, _, _) => capturedUrl = url);

        var mangaDex = new MangaDex(settings, mockClient.Object);

        await mangaDex.SearchSeries("Test");

        Assert.Contains("availableTranslatedLanguage%5B%5D=fr", capturedUrl);
    }

    [Fact]
    public async Task GetRailAsync_PopulatesTags_FromMangaDexTags()
    {
        var json = """
        { "result":"ok","total":1,"data":[ {
            "id":"m1",
            "attributes":{ "title":{"en":"X"}, "description":{"en":"d"}, "status":"ongoing",
                "tags":[ {"type":"tag","attributes":{"name":{"en":"Action"}}}, {"type":"tag","attributes":{"name":{"en":"Horror"}}} ] },
            "relationships":[ {"type":"cover_art","attributes":{"fileName":"c.jpg"}} ] } ] }
        """;

        var entries = await new MangaDex(CreateSettings(), CreateMockClient(json).Object).GetRailAsync("mangadex-popular", default);

        Assert.Equal(new[] { "Action", "Horror" }, Assert.Single(entries).Tags);
    }

    [Fact]
    public void Rails_DeclaresPopularAndLatest_AsManga()
    {
        var rails = new MangaDex(CreateSettings(), CreateMockClient("{}").Object).Rails;

        Assert.Equal(["mangadex-popular", "mangadex-latest"], rails.Select(r => r.Id));
        Assert.All(rails, r => Assert.Equal(ContentType.Manga, r.ContentType));
    }

    [Fact]
    public async Task GetRailAsync_Popular_ScopesToLanguage_AndBuildsByUrlResolvableEntries()
    {
        var settings = CreateSettings();
        settings.DownloadLanguage = "en";
        string capturedUrl = "";
        var mock = new Mock<IHttpRequester>();
        mock.Setup(c => c.MakeRequest(It.IsAny<string>(), It.IsAny<RequestType>(), It.IsAny<string>(), It.IsAny<CancellationToken?>()))
            .ReturnsAsync(() => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(OneMangaPage(1), Encoding.UTF8, "application/json") })
            .Callback<string, RequestType, string, CancellationToken?>((url, _, _, _) => capturedUrl = url);

        var entries = await new MangaDex(settings, mock.Object).GetRailAsync("mangadex-popular", default);

        Assert.Contains("order%5BfollowedCount%5D=desc", capturedUrl);
        Assert.Contains("availableTranslatedLanguage%5B%5D=en", capturedUrl); // scoped to the download language
        var entry = Assert.Single(entries);
        Assert.Equal("First Page Series", entry.Title);
        // by-URL resolvable: a real mangadex.org title URL the connector's GetSeriesFromUrl handles.
        Assert.Equal("https://mangadex.org/title/manga-1", entry.Url);
        Assert.Equal("MangaDex", entry.Source);
    }

    private static string OneMangaPage(int total) => $$"""
        {
            "result": "ok",
            "total": {{total}},
            "data": [
                {
                    "id": "manga-1",
                    "attributes": {
                        "title": { "en": "First Page Series" },
                        "description": { "en": "desc" },
                        "status": "ongoing"
                    },
                    "relationships": [
                        { "type": "cover_art", "attributes": { "fileName": "cover.jpg" } }
                    ]
                }
            ]
        }
        """;

    private static Mock<IHttpRequester> SequencedClient(params HttpResponseMessage[] responses)
    {
        var mock = new Mock<IHttpRequester>();
        var seq = mock.SetupSequence(c => c.MakeRequest(It.IsAny<string>(), It.IsAny<RequestType>(), It.IsAny<string>(), It.IsAny<CancellationToken?>()));
        foreach (var r in responses)
            seq = seq.ReturnsAsync(r);
        return mock;
    }

    [Fact]
    public async Task SearchManga_KeepsResultsGathered_WhenLaterPageFails()
    {
        // total > Limit forces a second page; the second request fails. Results from page 1 must survive.
        var page1 = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(OneMangaPage(total: 150), Encoding.UTF8, "application/json")
        };
        var page2Fail = new HttpResponseMessage(HttpStatusCode.InternalServerError)
        {
            Content = new StringContent("", Encoding.UTF8, "application/json")
        };

        var settings = CreateSettings();
        var mangaDex = new MangaDex(settings, SequencedClient(page1, page2Fail).Object);

        var results = await mangaDex.SearchSeries("Test");

        Assert.Single(results);
        Assert.Equal("First Page Series", results[0].Item1.Name);
    }

    [Fact]
    public async Task SearchManga_DoesNotRequestBeyondOffsetCap()
    {
        // MangaDex hard-caps offset at 10000. Even if total claims far more, we must stop requesting
        // (Limit=100 => at most 100 pages) instead of looping into guaranteed errors.
        var settings = CreateSettings();
        int requestCount = 0;
        var mock = new Mock<IHttpRequester>();
        mock.Setup(c => c.MakeRequest(It.IsAny<string>(), It.IsAny<RequestType>(), It.IsAny<string>(), It.IsAny<CancellationToken?>()))
            .ReturnsAsync(() => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"result\":\"ok\",\"total\":1000000,\"data\":[]}", Encoding.UTF8, "application/json")
            })
            .Callback(() => requestCount++);

        var mangaDex = new MangaDex(settings, mock.Object);

        await mangaDex.SearchSeries("Test");

        Assert.True(requestCount <= 100, $"Expected at most 100 page requests (offset cap), but made {requestCount}.");
    }

    [Fact]
    public async Task SearchManga_Contract_IsAsync()
    {
        // This test defines our new async contract.
        // It will fail to compile initially until we refactor the base class and implementation.
        var json = "{\"result\":\"ok\",\"data\":[],\"total\":0}";
        var settings = CreateSettings();
        var mockClient = CreateMockClient(json);
        var mangaDex = new MangaDex(settings, mockClient.Object);

        // We EXPECT to await this now
        var results = await mangaDex.SearchSeries("One Piece");

        Assert.NotNull(results);
    }

    private static readonly string[] AllContentRatings =
        ["contentRating%5B%5D=safe", "contentRating%5B%5D=suggestive", "contentRating%5B%5D=erotica", "contentRating%5B%5D=pornographic"];

    private static (MangaDex, List<string>) MangaDexCapturingUrls(string json)
    {
        List<string> urls = [];
        var mock = new Mock<IHttpRequester>();
        mock.Setup(c => c.MakeRequest(It.IsAny<string>(), It.IsAny<RequestType>(), It.IsAny<string>(), It.IsAny<CancellationToken?>()))
            .ReturnsAsync(() => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") })
            .Callback<string, RequestType, string, CancellationToken?>((url, _, _, _) => urls.Add(url));
        return (new MangaDex(CreateSettings(), mock.Object), urls);
    }

    [Fact]
    public async Task SearchManga_RequestsEveryContentRating()
    {
        var (mangaDex, urls) = MangaDexCapturingUrls("{\"result\":\"ok\",\"data\":[]}");

        await mangaDex.SearchSeries("Test");

        Assert.All(AllContentRatings, rating => Assert.Contains(rating, Assert.Single(urls)));
    }

    [Fact]
    public async Task GetChapters_RequestsEveryContentRating()
    {
        var (mangaDex, urls) = MangaDexCapturingUrls("{\"result\":\"ok\",\"total\":0,\"data\":[]}");

        await mangaDex.GetChapters(CreateDummySeries(mangaDex));

        Assert.All(AllContentRatings, rating => Assert.Contains(rating, Assert.Single(urls)));
    }

    [Fact]
    public async Task GetRailAsync_RequestsEveryContentRating()
    {
        var (mangaDex, urls) = MangaDexCapturingUrls(OneMangaPage(1));

        await mangaDex.GetRailAsync("mangadex-latest", default);

        Assert.All(AllContentRatings, rating => Assert.Contains(rating, Assert.Single(urls)));
    }

    private static HttpResponseMessage JsonResponse(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static (MangaDex mangaDex, List<string> urls) MangaDexResponding(Func<string, HttpResponseMessage> responder)
    {
        var urls = new List<string>();
        var requester = new Mock<IHttpRequester>();
        requester
            .Setup(c => c.MakeRequest(It.IsAny<string>(), It.IsAny<RequestType>(), It.IsAny<string>(), It.IsAny<CancellationToken?>()))
            .ReturnsAsync((string url, RequestType _, string? _, CancellationToken? _) =>
            {
                urls.Add(url);
                return responder(url);
            });
        return (new MangaDex(CreateSettings(), requester.Object), urls);
    }

    private static string Aggregate(params (int volume, string[] chapters)[] volumes) =>
        "{ \"volumes\": { " + string.Join(", ", volumes.Select(v =>
            $"\"{v.volume}\": {{ \"volume\": \"{v.volume}\", \"chapters\": {{ " +
            string.Join(", ", v.chapters.Select(c => $"\"{c}\": {{ \"chapter\": \"{c}\" }}")) + " } }")) + " } }";

    [Fact]
    public async Task GetVolumeMap_MapsEveryChapterToItsVolume()
    {
        var (mangaDex, _) = MangaDexResponding(_ => JsonResponse(Aggregate((1, ["1", "2"]), (2, ["3", "4"]), (3, ["5"]))));

        var map = await mangaDex.GetVolumeMapAsync("md-1", VolumeLanguages.EnglishOnly, CancellationToken.None);

        Assert.Equal(new Dictionary<string, int> { ["1"] = 1, ["2"] = 1, ["3"] = 2, ["4"] = 2, ["5"] = 3 }, map);
    }

    [Fact]
    public async Task GetVolumeMap_EnglishOnly_MakesOneEnglishRequest()
    {
        var (mangaDex, urls) = MangaDexResponding(_ => JsonResponse(Aggregate((1, ["1"]))));

        await mangaDex.GetVolumeMapAsync("md-1", VolumeLanguages.EnglishOnly, CancellationToken.None);

        var url = Assert.Single(urls);
        Assert.Contains("manga/md-1/aggregate", url);
        Assert.Contains("translatedLanguage[]=en", url);
    }

    [Fact]
    public async Task GetVolumeMap_EnglishThenAll_AsksForEnglishAndThenForEveryLanguage()
    {
        var (mangaDex, urls) = MangaDexResponding(_ => JsonResponse(Aggregate((1, ["1"]))));

        await mangaDex.GetVolumeMapAsync("md-1", VolumeLanguages.EnglishThenAll, CancellationToken.None);

        Assert.Equal(2, urls.Count);
        Assert.Contains("translatedLanguage", urls[0]);
        Assert.DoesNotContain("translatedLanguage", urls[1]);
    }

    [Fact]
    public async Task GetVolumeMap_EnglishThenAll_PrefersEnglishAndFillsTheGapsFromOtherLanguages()
    {
        var (mangaDex, _) = MangaDexResponding(url => url.Contains("translatedLanguage")
            ? JsonResponse(Aggregate((5, ["1"])))
            : JsonResponse(Aggregate((1, ["1", "2"]))));

        var map = await mangaDex.GetVolumeMapAsync("md-1", VolumeLanguages.EnglishThenAll, CancellationToken.None);

        Assert.Equal(5, map["1"]);
        Assert.Equal(1, map["2"]);
    }

    [Theory]
    [InlineData(VolumeLanguages.EnglishOnly)]
    [InlineData(VolumeLanguages.EnglishThenAll)]
    public async Task GetVolumeMap_WhenAChapterIsTaggedInSeveralVolumes_TheSmallestWins(VolumeLanguages languages)
    {
        var (mangaDex, _) = MangaDexResponding(_ => JsonResponse(Aggregate((3, ["7"]), (2, ["7"]))));

        var map = await mangaDex.GetVolumeMapAsync("md-1", languages, CancellationToken.None);

        Assert.Equal(2, map["7"]);
    }

    [Fact]
    public async Task GetVolumeMap_WhenTheRequestFails_ReturnsAnEmptyMap()
    {
        var (mangaDex, _) = MangaDexResponding(_ => JsonResponse("{}", HttpStatusCode.InternalServerError));

        Assert.Empty(await mangaDex.GetVolumeMapAsync("md-1", VolumeLanguages.EnglishThenAll, CancellationToken.None));
    }

    [Theory]
    [InlineData("""{ "volumes": [] }""")]
    [InlineData("""{ "volumes": {} }""")]
    public async Task GetVolumeMap_WhenThereAreNoVolumes_ReturnsAnEmptyMap(string json)
    {
        var (mangaDex, _) = MangaDexResponding(_ => JsonResponse(json));

        Assert.Empty(await mangaDex.GetVolumeMapAsync("md-1", VolumeLanguages.EnglishOnly, CancellationToken.None));
    }

    [Fact]
    public async Task GetVolumeMap_SkipsAVolumeWithANonNumericLabel()
    {
        var (mangaDex, _) = MangaDexResponding(_ => JsonResponse(
            """{ "volumes": { "none": { "volume": "none", "chapters": { "1": { "chapter": "1" } } }, "2": { "volume": "2", "chapters": { "3": { "chapter": "3" } } } } }"""));

        var map = await mangaDex.GetVolumeMapAsync("md-1", VolumeLanguages.EnglishOnly, CancellationToken.None);

        Assert.Equal(new Dictionary<string, int> { ["3"] = 2 }, map);
    }

    [Fact]
    public async Task GetVolumeMap_NormalizesLeadingZerosInChapterNumbers()
    {
        var (mangaDex, _) = MangaDexResponding(_ => JsonResponse(Aggregate((1, ["01", "002.5"]))));

        var map = await mangaDex.GetVolumeMapAsync("md-1", VolumeLanguages.EnglishOnly, CancellationToken.None);

        Assert.Equal(["1", "2.5"], map.Keys.Order());
    }

    private const string SearchJson = """
        { "data": [
          { "id": "md-1",
            "attributes": { "title": { "ja-ro": "Dandadan JP", "en": "Dandadan" }, "lastChapter": "152", "links": { "al": "132029" } },
            "relationships": [ { "type": "cover_art" }, { "type": "author", "attributes": { "name": "Yukinobu Tatsu" } } ] },
          { "id": "md-2",
            "attributes": { "title": { "ja-ro": "Only Romaji" }, "lastChapter": "" },
            "relationships": [] }
        ] }
        """;

    [Fact]
    public async Task SearchCandidates_MapsIdTitleAuthorChapterCountAndAniListId()
    {
        var (mangaDex, _) = MangaDexResponding(_ => JsonResponse(SearchJson));

        var results = await mangaDex.SearchCandidatesAsync("Dandadan", CancellationToken.None);

        var first = results[0];
        Assert.Equal(("md-1", "Dandadan", "Yukinobu Tatsu", 152, "132029"),
            (first.MangaDexId, first.Title, first.Author, first.ChapterCount, first.AniListId));
    }

    [Fact]
    public async Task SearchCandidates_FallsBackToTheFirstTitleWhenThereIsNoEnglishOne_AndToZeroChapters()
    {
        var (mangaDex, _) = MangaDexResponding(_ => JsonResponse(SearchJson));

        var second = (await mangaDex.SearchCandidatesAsync("x", CancellationToken.None))[1];

        Assert.Equal("Only Romaji", second.Title);
        Assert.Equal(0, second.ChapterCount);
        Assert.Null(second.Author);
        Assert.Null(second.AniListId);
    }

    [Fact]
    public async Task SearchCandidates_AsksForTenResultsWithAuthorsAndEscapesTheTitle()
    {
        var (mangaDex, urls) = MangaDexResponding(_ => JsonResponse(SearchJson));

        await mangaDex.SearchCandidatesAsync("Dr. Stone & more", CancellationToken.None);

        var url = Assert.Single(urls);
        Assert.Contains("title=Dr.%20Stone%20%26%20more", url);
        Assert.Contains("limit=10", url);
        Assert.Contains("includes[]=author", url);
    }

    [Fact]
    public async Task SearchCandidates_WhenTheRequestFails_ReturnsNothing()
    {
        var (mangaDex, _) = MangaDexResponding(_ => JsonResponse("{}", HttpStatusCode.TooManyRequests));

        Assert.Empty(await mangaDex.SearchCandidatesAsync("Berserk", CancellationToken.None));
    }
}
