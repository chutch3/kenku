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
/// Matching a series to its external entry: the automatic decision (an AniList id is authoritative,
/// otherwise a scored title and chapter-count match) and the ranked candidates offered for a manual match.
/// </summary>
public class SeriesMatcherTests
{
    private readonly Mock<IMangaDex> _mangaDex = new();
    private readonly Mock<IAniListClient> _aniList = new();

    private SeriesMatcher Matcher() => new(_mangaDex.Object, _aniList.Object);

    private static SchemaSeries Series(string name, int chapters = 0, string? author = null, string? aniListUrl = null)
    {
        var series = new SchemaSeries(name, "", "", SeriesReleaseStatus.Continuing,
            author is null ? [] : [new Author(author)], [], aniListUrl is null ? [] : [new Link("AniList", aniListUrl)], []);
        for (int i = 0; i < chapters; i++)
            series.Chapters.Add(new SchemaChapter(series, (i + 1).ToString(), null));
        return series;
    }

    private static MangaDexSearchResult Result(string id, string title, int chapters = 0, string? author = null, string? aniListId = null) =>
        new() { MangaDexId = id, Title = title, ChapterCount = chapters, Author = author, AniListId = aniListId };

    private void MangaDexReturns(params MangaDexSearchResult[] results) =>
        _mangaDex.Setup(s => s.SearchCandidatesAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(results.ToList());

    [Fact]
    public async Task Decide_WhenTheSearchFails_ReportsItWithoutADecision()
    {
        _mangaDex.Setup(s => s.SearchCandidatesAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(new HttpRequestException());

        var decision = await Matcher().DecideAsync(Series("Dandadan"), 10, CancellationToken.None);

        Assert.Equal(AutoMatchKind.SearchFailed, decision.Kind);
    }

    [Fact]
    public async Task Decide_WhenNothingIsFound_ReportsNoCandidates()
    {
        MangaDexReturns();

        var decision = await Matcher().DecideAsync(Series("Dandadan"), 10, CancellationToken.None);

        Assert.Equal(AutoMatchKind.NoCandidates, decision.Kind);
    }

    [Fact]
    public async Task Decide_AnAniListIdMatchIsAuthoritative_EvenAgainstAHigherScoringDecoy()
    {
        MangaDexReturns(Result("decoy", "Dandadan", 150), Result("real", "Dandadan (Webcomic)", 5, aniListId: "132029"));
        SchemaSeries series = Series("Dandadan", 150, aniListUrl: "https://anilist.co/manga/132029");

        var decision = await Matcher().DecideAsync(series, 150, CancellationToken.None);

        Assert.Equal(AutoMatchKind.Decided, decision.Kind);
        Assert.Equal(MetadataSourceStatus.AutoMatched, decision.Status);
        Assert.Equal("real", decision.TopId);
        Assert.True(decision.ByAniListId);
        Assert.Equal(1f, decision.TopScore);
    }

    [Fact]
    public async Task Decide_AStrongSoleCandidateIsAutoMatched()
    {
        MangaDexReturns(Result("md-1", "Dandadan", 150));

        var decision = await Matcher().DecideAsync(Series("Dandadan"), 150, CancellationToken.None);

        Assert.Equal(MetadataSourceStatus.AutoMatched, decision.Status);
        Assert.Equal("md-1", decision.TopId);
        Assert.False(decision.ByAniListId);
        Assert.True(decision.TopScore >= 0.9f);
    }

    [Fact]
    public async Task Decide_WhenTheCandidateHasNoChapterCount_ItScoresOnTheTitleAlone()
    {
        MangaDexReturns(Result("md-1", "Dandadan", 0));

        var decision = await Matcher().DecideAsync(Series("Dandadan"), 150, CancellationToken.None);

        Assert.Equal(MetadataSourceStatus.AutoMatched, decision.Status);
        Assert.Equal(1f, decision.TopScore, 0.0001f);
    }

    [Fact]
    public async Task Decide_TwoCandidatesScoringAlike_AreAmbiguous()
    {
        MangaDexReturns(Result("a", "Dandadan", 150), Result("b", "Dandadan", 150));

        var decision = await Matcher().DecideAsync(Series("Dandadan"), 150, CancellationToken.None);

        Assert.Equal(MetadataSourceStatus.Ambiguous, decision.Status);
    }

    [Fact]
    public async Task Decide_WhenOneOfTwoCandidatesClearlyLeads_ItIsAutoMatched()
    {
        MangaDexReturns(Result("close", "Dandadan", 100), Result("exact", "Dandadan", 150));

        var decision = await Matcher().DecideAsync(Series("Dandadan"), 150, CancellationToken.None);

        Assert.Equal(MetadataSourceStatus.AutoMatched, decision.Status);
        Assert.Equal("exact", decision.TopId);
        Assert.True(decision.TopScore - decision.SecondScore >= 0.10f);
    }

    [Fact]
    public async Task Decide_AnUnrelatedCandidateIsNoMatch()
    {
        MangaDexReturns(Result("md-1", "Completely Different Title", 12));

        var decision = await Matcher().DecideAsync(Series("Dandadan"), 150, CancellationToken.None);

        Assert.Equal(MetadataSourceStatus.NoMatch, decision.Status);
    }

    [Fact]
    public async Task Rank_OffersMangaDexCandidatesBestFirst_WithReasons_AndNoMoreThanTen()
    {
        _mangaDex.Setup(s => s.SearchCandidatesAsync("dandadan", It.IsAny<CancellationToken>())).ReturnsAsync(
            [.. Enumerable.Range(0, 11).Select(i => Result($"x{i}", $"Other {i}", 3)), Result("best", "Dandadan", 3)]);

        var ranked = await Matcher().RankCandidatesAsync(Series("Dandadan", chapters: 3), "dandadan", "mangadex", CancellationToken.None);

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

        var ranked = await Matcher().RankCandidatesAsync(Series("Berserk", chapters: 3, author: "Kentaro Miura"), "berserk", "mangadex", CancellationToken.None);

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

        var ranked = await Matcher().RankCandidatesAsync(Series("Berserk", chapters: 3, author: "Kentaro Miura"), "berserk", "AniList", CancellationToken.None);

        var candidate = Assert.Single(ranked);
        Assert.Equal("30002", candidate.ExternalId);
        Assert.Equal("30002", candidate.MangaDexId);
        Assert.Equal(3, candidate.ChapterCount);
        _mangaDex.Verify(s => s.SearchCandidatesAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
