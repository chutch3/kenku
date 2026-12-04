using API.Schema.SeriesContext;
using API.Volumes.Matching;
using API.Sources.Manga;
using Moq;
using Xunit;
using SchemaChapter = API.Schema.SeriesContext.Chapter;
using SchemaSeries = API.Schema.SeriesContext.Series;

namespace API.Tests.Unit.Volumes.Matching;

/// <summary>
/// Matching a series to its external entry automatically: an AniList id is authoritative, otherwise a
/// scored title and chapter-count match.
/// </summary>
public class SeriesMatcherTests
{
    private readonly Mock<IMangaDex> _mangaDex = new();

    private SeriesMatcher Matcher() => new(_mangaDex.Object);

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
}
