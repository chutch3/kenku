using System.Net;
using System.Net.Http;
using Xunit;
using API.Discovery;
using API.Sources.AniList;
using API.Tests;

namespace API.Tests.Unit.Sources.AniList;

/// <summary>Parsing is pinned against a captured live response (2026-06-11).</summary>
public class AniListClientTests
{
    private const string TrendingJson = """
    {"data":{"Page":{"media":[
      {"title":{"romaji":"Pick Me Up!","english":"Pick Me Up"},
       "coverImage":{"large":"https://s4.anilist.co/file/bx159441.jpg"},
       "siteUrl":"https://anilist.co/manga/159441",
       "description":"1-Star heroes are just fodder.<br><br>(Source: Tapas)"},
      {"title":{"romaji":"ONE PIECE","english":null},
       "coverImage":{"large":"https://s4.anilist.co/file/bx30013.jpg"},
       "siteUrl":"https://anilist.co/manga/30013",
       "description":null}
    ]}}}
    """;

    [Fact]
    public void ParseMedia_MapsEntries_PreferringEnglishTitles()
    {
        List<DiscoveryEntry> entries = AniListClient.ParseMedia(TrendingJson);

        Assert.Equal(2, entries.Count);
        Assert.Equal("Pick Me Up", entries[0].Title);
        Assert.Equal("https://s4.anilist.co/file/bx159441.jpg", entries[0].CoverUrl);
        Assert.Equal("https://anilist.co/manga/159441", entries[0].Url);
        Assert.Equal("AniList", entries[0].Source);
        // Roman title when no english one; html stripped from the blurb.
        Assert.Equal("ONE PIECE", entries[1].Title);
        Assert.DoesNotContain("<br>", entries[0].Blurb);
        Assert.Contains("1-Star heroes", entries[0].Blurb);
    }

    [Fact]
    public void ParseMedia_MapsGenresToTags()
    {
        string json = """
        {"data":{"Page":{"media":[
          {"title":{"romaji":"X","english":"X"},"coverImage":{"large":"c"},"siteUrl":"u","description":"d","genres":["Action","Horror"]}
        ]}}}
        """;

        var entries = AniListClient.ParseMedia(json);

        Assert.Equal(new[] { "Action", "Horror" }, Assert.Single(entries).Tags);
    }

    [Fact]
    public void ParseMedia_Throws_OnAnUnexpectedShape()
    {
        Assert.ThrowsAny<Exception>(() => AniListClient.ParseMedia("""{"errors":[{"message":"boom"}]}"""));
    }

    [Fact]
    public void BuildRequestBody_OmitsAbsentFilters()
    {
        string body = AniListClient.BuildRequestBody(AniListShelf.Trending, 20);

        Assert.Contains("TRENDING_DESC", body);
        Assert.Contains("\"perPage\":20", body);
        // GraphQL treats an unprovided nullable variable as "argument not supplied" — an explicit
        // null would instead filter on genre being null.
        Assert.DoesNotContain("genre", body.Split("variables")[1]);
        Assert.DoesNotContain("startDateGreater", body.Split("variables")[1]);
    }

    [Fact]
    public void BuildRequestBody_IncludesGenreAndFuzzyStartDate()
    {
        string body = AniListClient.BuildRequestBody(new AniListShelf("POPULARITY_DESC", Genre: "Action", MinStartYear: 2026), 10);

        Assert.Contains("\"genre\":\"Action\"", body);
        Assert.Contains("\"startDateGreater\":20260000", body);
    }

    private static HttpResponseMessage Json(string json) =>
        new(HttpStatusCode.OK) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };

    private static HttpResponseMessage Fail() =>
        new(HttpStatusCode.InternalServerError);

    private static AniListClient CreateService(Func<HttpRequestMessage, HttpResponseMessage> handler) =>
        new(new HttpClient(new FakeHttpMessageHandler(handler)));

    [Fact]
    public async Task SearchAsync_SuccessfulResponse_MapsResultsCorrectly()
    {
        var service = CreateService(_ => Json("""
            {
              "data": {
                "Page": {
                  "media": [
                    {
                      "id": 12345,
                      "title": { "romaji": "Berserk", "english": "Berserk" },
                      "staff": { "nodes": [{ "name": { "full": "Kentaro Miura" } }] },
                      "chapters": 364,
                      "volumes": 41
                    }
                  ]
                }
              }
            }
            """));

        var results = await service.SearchAsync("Berserk");

        Assert.Single(results);
        Assert.Equal(12345, results[0].AniListId);
        Assert.Equal("Berserk", results[0].Title);
        Assert.Equal("Kentaro Miura", results[0].Author);
        Assert.Equal(364, results[0].ChapterCount);
        Assert.Equal(41, results[0].VolumeCount);
    }

    [Fact]
    public async Task SearchAsync_PrefersEnglishTitleOverRomaji()
    {
        var service = CreateService(_ => Json("""
            {
              "data": {
                "Page": {
                  "media": [
                    {
                      "id": 99,
                      "title": { "romaji": "Shingeki no Kyojin", "english": "Attack on Titan" },
                      "staff": { "nodes": [] },
                      "chapters": 139,
                      "volumes": 34
                    }
                  ]
                }
              }
            }
            """));

        var results = await service.SearchAsync("Attack on Titan");

        Assert.Single(results);
        Assert.Equal("Attack on Titan", results[0].Title);
    }

    [Fact]
    public async Task SearchAsync_FallsBackToRomajiWhenEnglishIsNull()
    {
        var service = CreateService(_ => Json("""
            {
              "data": {
                "Page": {
                  "media": [
                    {
                      "id": 77,
                      "title": { "romaji": "Vinland Saga", "english": null },
                      "staff": { "nodes": [] },
                      "chapters": null,
                      "volumes": null
                    }
                  ]
                }
              }
            }
            """));

        var results = await service.SearchAsync("Vinland Saga");

        Assert.Single(results);
        Assert.Equal("Vinland Saga", results[0].Title);
        Assert.Null(results[0].ChapterCount);
        Assert.Null(results[0].VolumeCount);
    }

    [Fact]
    public async Task SearchAsync_NoStaffNodes_AuthorIsNull()
    {
        var service = CreateService(_ => Json("""
            {
              "data": {
                "Page": {
                  "media": [
                    {
                      "id": 55,
                      "title": { "romaji": "Some Series", "english": null },
                      "staff": { "nodes": [] },
                      "chapters": 10,
                      "volumes": 2
                    }
                  ]
                }
              }
            }
            """));

        var results = await service.SearchAsync("Some Series");

        Assert.Single(results);
        Assert.Null(results[0].Author);
    }

    [Fact]
    public async Task SearchAsync_EmptyMediaArray_ReturnsEmptyList()
    {
        var service = CreateService(_ => Json("""
            {
              "data": {
                "Page": {
                  "media": []
                }
              }
            }
            """));

        var results = await service.SearchAsync("Nothing");

        Assert.Empty(results);
    }

    [Fact]
    public async Task SearchAsync_HttpError_ReturnsEmptyList()
    {
        var service = CreateService(_ => Fail());

        var results = await service.SearchAsync("Anything");

        Assert.Empty(results);
    }

    [Fact]
    public async Task SearchAsync_MalformedJson_ReturnsEmptyList()
    {
        var service = CreateService(_ => Json("not valid json {{{"));

        var results = await service.SearchAsync("Anything");

        Assert.Empty(results);
    }

    [Fact]
    public async Task SearchAsync_MultipleResults_MapsAll()
    {
        var service = CreateService(_ => Json("""
            {
              "data": {
                "Page": {
                  "media": [
                    {
                      "id": 1,
                      "title": { "romaji": "Alpha", "english": "Alpha" },
                      "staff": { "nodes": [{ "name": { "full": "Author A" } }] },
                      "chapters": 100,
                      "volumes": 10
                    },
                    {
                      "id": 2,
                      "title": { "romaji": "Beta", "english": null },
                      "staff": { "nodes": [{ "name": { "full": "Author B" } }] },
                      "chapters": 50,
                      "volumes": 5
                    }
                  ]
                }
              }
            }
            """));

        var results = await service.SearchAsync("Alpha");

        Assert.Equal(2, results.Count);
        Assert.Equal(1, results[0].AniListId);
        Assert.Equal("Alpha", results[0].Title);
        Assert.Equal("Author A", results[0].Author);
        Assert.Equal(2, results[1].AniListId);
        Assert.Equal("Beta", results[1].Title);
        Assert.Equal("Author B", results[1].Author);
    }

    [Fact]
    public async Task SearchAsync_SendsPostRequestToAniListGraphqlEndpoint()
    {
        HttpRequestMessage? captured = null;
        var service = CreateService(req =>
        {
            captured = req;
            return Json("""
                {
                  "data": {
                    "Page": {
                      "media": []
                    }
                  }
                }
                """);
        });

        await service.SearchAsync("test query");

        Assert.NotNull(captured);
        Assert.Equal(HttpMethod.Post, captured.Method);
        Assert.Equal("https://graphql.anilist.co/", captured.RequestUri!.ToString());
    }
}
