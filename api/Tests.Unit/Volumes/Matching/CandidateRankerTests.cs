using API.Schema.SeriesContext;
using API.Volumes.Matching;
using API.Sources.Manga;
using API.Sources.AniList;
using Moq;
using Xunit;
using SchemaChapter = API.Schema.SeriesContext.Chapter;
using SchemaSeries = API.Schema.SeriesContext.Series;

namespace API.Tests.Unit.Volumes.Matching;

/// <summary>
/// The ranked candidates offered for a manual match: scored on title, chapter count and author, best first,
/// each with the reasons it scored well.
/// </summary>
public class CandidateRankerTests
{
    private readonly Mock<IMangaDex> _mangaDex = new();
    private readonly Mock<IAniListClient> _aniList = new();

    private CandidateRanker Ranker() => new(_mangaDex.Object, _aniList.Object);

    private static SchemaSeries Series(string name, int chapters = 0, string? author = null)
    {
        var series = new SchemaSeries(name, "", "", SeriesReleaseStatus.Continuing,
            author is null ? [] : [new Author(author)], [], [], []);
        for (int i = 0; i < chapters; i++)
            series.Chapters.Add(new SchemaChapter(series, (i + 1).ToString(), null));
        return series;
    }

    private static MangaDexSearchResult Result(string id, string title, int chapters = 0, string? author = null) =>
        new() { MangaDexId = id, Title = title, ChapterCount = chapters, Author = author };

    [Fact]
    public async Task Rank_OffersMangaDexCandidatesBestFirst_WithReasons_AndNoMoreThanTen()
    {
        _mangaDex.Setup(s => s.SearchCandidatesAsync("dandadan", It.IsAny<CancellationToken>())).ReturnsAsync(
            [.. Enumerable.Range(0, 11).Select(i => Result($"x{i}", $"Other {i}", 3)), Result("best", "Dandadan", 3)]);

        var ranked = await Ranker().RankAsync(Series("Dandadan", chapters: 3), "dandadan", "mangadex", CancellationToken.None);

        Assert.Equal(10, ranked.Count);
        Assert.Equal("best", ranked[0].MangaDexId);
        Assert.Contains("Title is very similar", ranked[0].MatchReasons);
        Assert.Contains("Chapter count matches closely", ranked[0].MatchReasons);
        Assert.Equal(ranked.OrderByDescending(c => c.Score).Select(c => c.MangaDexId), ranked.Select(c => c.MangaDexId));
    }

    [Fact]
    public async Task Rank_ABetterAuthorMatchScoresHigher_AndIsGivenAsAReason()
    {
        _mangaDex.Setup(s => s.SearchCandidatesAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(
            [Result("other", "Berserk", 3, author: "Someone Else"), Result("same", "Berserk", 3, author: "Kentaro Miura")]);

        var ranked = await Ranker().RankAsync(Series("Berserk", chapters: 3, author: "Kentaro Miura"), "berserk", "mangadex", CancellationToken.None);

        Assert.Equal(["same", "other"], ranked.Select(c => c.MangaDexId));
        Assert.Contains("Author matches", ranked[0].MatchReasons);
        Assert.DoesNotContain("Author matches", ranked[1].MatchReasons);
        Assert.Equal(1f, ranked[0].Score, 0.0001f);
    }

    [Fact]
    public async Task Rank_ForAniList_SearchesAniList_AndUsesTheAniListIdAsTheExternalId()
    {
        _aniList.Setup(s => s.SearchAsync("berserk", It.IsAny<CancellationToken>())).ReturnsAsync(
            [new AniListSearchResult { AniListId = 30002, Title = "Berserk", Author = "Kentaro Miura", ChapterCount = 3 }]);

        var ranked = await Ranker().RankAsync(Series("Berserk", chapters: 3, author: "Kentaro Miura"), "berserk", "AniList", CancellationToken.None);

        var candidate = Assert.Single(ranked);
        Assert.Equal("30002", candidate.ExternalId);
        Assert.Equal("30002", candidate.MangaDexId);
        Assert.Equal(3, candidate.ChapterCount);
        _mangaDex.Verify(s => s.SearchCandidatesAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
