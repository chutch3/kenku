using System.Text.RegularExpressions;
using API.Schema.SeriesContext;
using API.Volumes.Matching.Dtos;
using API.Sources.Manga;
using API.Sources.AniList;

namespace API.Volumes.Matching;

/// <summary>
/// Offers the candidates a person picks from when matching a series by hand: the top ten entries from
/// MangaDex or AniList for a query, best first, each scored on title, chapter count and author with the
/// reasons it scored well.
/// </summary>
public class CandidateRanker(IMangaDex mangaDex, IAniListClient aniListClient)
{
    private record Entry(string Id, string Title, string? Author, int ChapterCount);

    public async Task<List<MetadataSourceCandidate>> RankAsync(Series series, string query, string source, CancellationToken ct)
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
            var results = await mangaDex.SearchCandidatesAsync(query, ct);
            entries = results.Select(r => new Entry(r.MangaDexId, r.Title, r.Author, r.ChapterCount));
        }

        return entries
            .Select(e => new MetadataSourceCandidate(e.Id, e.Title, e.Author, e.ChapterCount,
                RankScore(query, e, ourChapterCount, ourAuthor), RankReasons(query, e, ourChapterCount, ourAuthor), e.Id))
            .OrderByDescending(c => c.Score)
            .Take(10)
            .ToList();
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

    private static string NormalizeForRanking(string s) =>
        Regex.Replace(s.ToLowerInvariant(), @"[^\w\s]", "").Trim();
}
