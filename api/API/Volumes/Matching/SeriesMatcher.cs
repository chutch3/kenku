using System.Text.RegularExpressions;
using API.Schema.SeriesContext;
using API.Volumes.Matching.Dtos;
using API.Metadata;
using API.Sources.AniList;
using log4net;

namespace API.Volumes.Matching;

public enum AutoMatchKind
{
    SearchFailed,
    NoCandidates,
    Decided
}

/// <summary>The outcome of trying to match a series automatically; <see cref="Status"/> and the ids only mean something when decided.</summary>
public record AutoMatchDecision(AutoMatchKind Kind, MetadataSourceStatus Status = MetadataSourceStatus.Unlinked,
    string? TopId = null, float TopScore = 0f, float SecondScore = 0f, bool ByAniListId = false)
{
    public string Label => Status switch
    {
        MetadataSourceStatus.AutoMatched when ByAniListId => "AutoMatched(anilist)",
        MetadataSourceStatus.AutoMatched => "AutoMatched",
        MetadataSourceStatus.Ambiguous => "Ambiguous",
        _ => "NoMatch"
    };
}

/// <summary>
/// Links a series to its entry in an external catalogue. <see cref="DecideAsync"/> is the automatic path:
/// an AniList id that agrees is authoritative, otherwise the best candidate must clearly beat the rest on
/// title and chapter count. <see cref="RankCandidatesAsync"/> offers the same kind of candidates, best
/// first with reasons, for a person to pick from. The two normalise titles differently (automatic matching
/// turns punctuation into spaces, ranking drops it) and are kept as they were, since unifying them would
/// change scores.
/// </summary>
public class SeriesMatcher(IMangaDexSearchService mangaDexSearchService, IAniListClient aniListClient)
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(SeriesMatcher));

    private static readonly Regex PunctuationRegex = new(@"[^\w\s]", RegexOptions.Compiled);
    private static readonly Regex WhitespaceRegex = new(@"\s+", RegexOptions.Compiled);
    private static readonly Regex AniListIdRegex = new(@"anilist\.co/manga/(\d+)", RegexOptions.Compiled);

    private record Entry(string Id, string Title, string? Author, int ChapterCount);

    /// <summary>The AniList id from the series' external links, if it carries one (e.g. captured from a
    /// connector page). This is the identifier we match against a MangaDex entry's <c>links.al</c>.</summary>
    public static string? AniListIdOf(Series series)
    {
        foreach (Link link in series.Links)
        {
            if (!link.LinkProvider.Equals("AniList", StringComparison.OrdinalIgnoreCase))
                continue;
            Match m = AniListIdRegex.Match(link.LinkUrl);
            if (m.Success)
                return m.Groups[1].Value;
        }

        return null;
    }

    public async Task<AutoMatchDecision> DecideAsync(Series series, int ourChapterCount, CancellationToken ct)
    {
        string normalizedTitle = NormalizeForAutoMatch(series.Name);
        List<MangaDexSearchResult> candidates;
        try
        {
            candidates = await mangaDexSearchService.SearchAsync(normalizedTitle, ct);
        }
        catch (Exception ex)
        {
            Log.Error($"Auto-match search failed for {series.Name}: {ex.Message}");
            return new AutoMatchDecision(AutoMatchKind.SearchFailed);
        }

        if (candidates.Count == 0)
            return new AutoMatchDecision(AutoMatchKind.NoCandidates);

        // An exact AniList-id match is authoritative — take it over any fuzzy title/count score. This is
        // what disambiguates e.g. a manga from its same-named webcomic when the title alone can't.
        string? ourAniListId = AniListIdOf(series);
        MangaDexSearchResult? idMatch = ourAniListId is null
            ? null
            : candidates.FirstOrDefault(c => string.Equals(c.AniListId, ourAniListId, StringComparison.Ordinal));
        if (idMatch is not null)
            return new AutoMatchDecision(AutoMatchKind.Decided, MetadataSourceStatus.AutoMatched, idMatch.MangaDexId, 1f, ByAniListId: true);

        var scored = candidates
            .Select(c => (candidate: c, score: AutoMatchScore(normalizedTitle, ourChapterCount, c)))
            .OrderByDescending(x => x.score)
            .ToList();
        float topScore = scored[0].score;
        float secondScore = scored.Count > 1 ? scored[1].score : 0f;
        string topId = scored[0].candidate.MangaDexId;

        MetadataSourceStatus status;
        if (topScore >= 0.90f && (scored.Count == 1 || topScore - secondScore >= 0.10f))
            status = MetadataSourceStatus.AutoMatched;
        else if (topScore >= 0.50f && scored.Count > 1 && topScore - secondScore < 0.10f)
            status = MetadataSourceStatus.Ambiguous;
        else
            status = MetadataSourceStatus.NoMatch;

        return new AutoMatchDecision(AutoMatchKind.Decided, status, topId, topScore, secondScore);
    }

    /// <summary>
    /// Attempts to auto-match the manga against MangaDex using weighted scoring.
    /// Sets MetadataSource.Status to AutoMatched, Ambiguous, or NoMatch and saves.
    /// If AutoMatched, immediately resolves volumes via the new ExternalId.
    /// If the volume fetch returns 0 mappings, rolls back to Unlinked.
    /// </summary>
    public async Task AutoMatchAsync(SeriesContext context, Series manga, List<Chapter> allChapters, CancellationToken ct)
    {
        AutoMatchDecision decision = await DecideAsync(manga, allChapters.Count, ct);

        if (decision.Kind == AutoMatchKind.SearchFailed)
            return;

        if (decision.Kind == AutoMatchKind.NoCandidates)
        {
            Log.Info($"Auto-match: no candidates found for {manga.Name}. Setting NoMatch.");
            manga.MetadataSource!.Status = MetadataSourceStatus.NoMatch;
            await context.Sync(ct, typeof(SeriesMatcher), nameof(AutoMatchAsync));
            return;
        }

        string topId = decision.TopId!;
        Log.Info($"Auto-match decision: seriesId={manga.Key} topCandidateId={topId} topScore={decision.TopScore:F4} secondScore={decision.SecondScore:F4} decision={decision.Label}");

        if (decision.Status == MetadataSourceStatus.AutoMatched)
        {
            // An id match is authoritative — persist the link even if no volumes come back yet (they can
            // arrive from the all-languages aggregate, Wikipedia, or a later run). A scored match is only
            // trusted enough to commit when it actually yields volumes; otherwise it's rolled back.
            Dictionary<string, int> map;
            try
            {
                map = await mangaDexSearchService.GetChapterToVolumeMapAsync(topId, ct);
            }
            catch (Exception ex)
            {
                Log.Error($"Auto-match volume fetch failed for {manga.Name} (externalId={topId}): {ex.Message}");
                if (!decision.ByAniListId)
                    return; // scored match: roll back on fetch failure
                map = [];
            }

            if (map.Count == 0 && !decision.ByAniListId)
            {
                Log.Info($"Auto-match succeeded for {manga.Name} but volume fetch returned 0 mappings. Rolling back to Unlinked.");
                await context.Sync(ct, typeof(SeriesMatcher), nameof(AutoMatchAsync));
                return;
            }

            // Commit the auto-match
            manga.MetadataSource!.ExternalId = topId;
            manga.MetadataSource.Status = MetadataSourceStatus.AutoMatched;
            manga.MetadataSource.MatchScore = decision.TopScore;

            // Apply volume assignments with Exact confidence, but never over a manual assignment —
            // the manual floor applies here too, not just in the merger.
            int mapped = 0;
            foreach (var chapter in allChapters)
            {
                if (chapter.MetadataConfidence == MetadataConfidence.Manual)
                    continue;
                if (map.TryGetValue(chapter.ChapterNumber, out int vol))
                {
                    chapter.AssignVolume(vol, MetadataConfidence.Exact);
                    mapped++;
                }
            }

            Log.Info($"Auto-match applied {mapped}/{allChapters.Count} volume assignments for {manga.Name}.");
        }
        else
        {
            manga.MetadataSource!.Status = decision.Status;
        }

        await context.Sync(ct, typeof(SeriesMatcher), nameof(AutoMatchAsync));
    }

    public async Task<List<MetadataSourceCandidate>> RankCandidatesAsync(Series series, string query, string source, CancellationToken ct)
    {
        int ourChapterCount = series.Chapters.Count;
        string? ourAuthor = series.Authors.FirstOrDefault()?.AuthorName;

        IEnumerable<Entry> entries;
        if (string.Equals(source, "anilist", StringComparison.OrdinalIgnoreCase))
        {
            var results = await aniListClient.SearchAsync(query, ct);
            entries = results.Select(r => new Entry(r.AniListId.ToString(), r.Title, r.Author, r.ChapterCount ?? 0));
        }
        else
        {
            var results = await mangaDexSearchService.SearchAsync(query, ct);
            entries = results.Select(r => new Entry(r.MangaDexId, r.Title, r.Author, r.ChapterCount));
        }

        return entries
            .Select(e => new MetadataSourceCandidate(e.Id, e.Title, e.Author, e.ChapterCount,
                RankScore(query, e, ourChapterCount, ourAuthor), RankReasons(query, e, ourChapterCount, ourAuthor), e.Id))
            .OrderByDescending(c => c.Score)
            .Take(10)
            .ToList();
    }

    private static float AutoMatchScore(string normalizedSeriesTitle, int ourChapterCount, MangaDexSearchResult candidate)
    {
        string candidateTitle = NormalizeForAutoMatch(candidate.Title);
        float titleSim = TitleSimilarity.JaroWinkler(normalizedSeriesTitle, candidateTitle);

        // MangaDex's lastChapter is frequently empty for ongoing series (e.g. Dandadan), which
        // leaves us with no chapter-count signal. When the count is unavailable, score on title
        // alone — otherwise a zero count-proximity drags a perfect title match (1.0) down to 0.65
        // and a correct, sole candidate gets rejected as NoMatch.
        if (ourChapterCount <= 0 || candidate.ChapterCount <= 0)
            return titleSim;

        int maxCount = Math.Max(ourChapterCount, candidate.ChapterCount);
        float countProximity = 1.0f - (float)Math.Abs(ourChapterCount - candidate.ChapterCount) / maxCount;
        return titleSim * 0.65f + countProximity * 0.35f;
    }

    private static float RankScore(string query, Entry candidate, int ourChapterCount, string? ourAuthor)
    {
        float titleSim = TitleSimilarity.JaroWinkler(NormalizeForRanking(query), NormalizeForRanking(candidate.Title));
        float countProx = ChapterCountProximity(ourChapterCount, candidate.ChapterCount);

        if (!AuthorKnown(candidate, ourAuthor))
            return titleSim * 0.65f + countProx * 0.35f;

        float authorMatch = AuthorMatches(candidate.Author!, ourAuthor!) ? 1f : 0f;
        return titleSim * 0.6f + countProx * 0.3f + authorMatch * 0.1f;
    }

    private static List<string> RankReasons(string query, Entry candidate, int ourChapterCount, string? ourAuthor)
    {
        var reasons = new List<string>();
        float titleSim = TitleSimilarity.JaroWinkler(NormalizeForRanking(query), NormalizeForRanking(candidate.Title));
        if (titleSim > 0.9f) reasons.Add("Title is very similar");
        else if (titleSim > 0.7f) reasons.Add("Title is somewhat similar");

        float countProx = ChapterCountProximity(ourChapterCount, candidate.ChapterCount);
        if (countProx > 0.9f) reasons.Add("Chapter count matches closely");
        else if (countProx > 0.7f) reasons.Add("Chapter count is similar");

        if (AuthorKnown(candidate, ourAuthor) && AuthorMatches(candidate.Author!, ourAuthor!))
            reasons.Add("Author matches");

        return reasons;
    }

    private static bool AuthorKnown(Entry candidate, string? ourAuthor) =>
        !string.IsNullOrEmpty(ourAuthor) && !string.IsNullOrEmpty(candidate.Author);

    private static bool AuthorMatches(string theirs, string ours) =>
        NormalizeForRanking(theirs).Contains(NormalizeForRanking(ours)) || NormalizeForRanking(ours).Contains(NormalizeForRanking(theirs));

    private static float ChapterCountProximity(int ours, int theirs)
    {
        if (ours == 0 && theirs == 0) return 1f;
        int max = Math.Max(ours, theirs);
        if (max == 0) return 1f;
        return 1f - (Math.Abs(ours - theirs) / (float)max);
    }

    private static string NormalizeForAutoMatch(string title)
    {
        string lower = title.ToLowerInvariant();
        string noPunct = PunctuationRegex.Replace(lower, " ");
        return WhitespaceRegex.Replace(noPunct, " ").Trim();
    }

    private static string NormalizeForRanking(string s) =>
        Regex.Replace(s.ToLowerInvariant(), @"[^\w\s]", "").Trim();
}
