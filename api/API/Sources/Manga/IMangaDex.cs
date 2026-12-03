namespace API.Sources.Manga;

/// <summary>Which languages' chapter tags to read when asking MangaDex for a series' volume map.</summary>
public enum VolumeLanguages
{
    /// <summary>English tags only.</summary>
    EnglishOnly,

    /// <summary>English tags first, with any gaps filled from every other language.</summary>
    EnglishThenAll
}

/// <summary>Raw result from a MangaDex search, before scoring.</summary>
public class MangaDexSearchResult
{
    public string MangaDexId { get; init; } = null!;
    public string Title { get; init; } = null!;
    public string? Author { get; init; }
    public int ChapterCount { get; init; }

    /// <summary>AniList id from the entry's external links (<c>links.al</c>), if present. Lets us match a
    /// series to the correct MangaDex entry by identifier instead of by a fuzzy title score.</summary>
    public string? AniListId { get; init; }
}

/// <summary>What the volume and matching code needs from MangaDex, beyond the source methods.</summary>
public interface IMangaDex
{
    /// <summary>Searches MangaDex for manga matching a title. A failed request yields no results.</summary>
    Task<List<MangaDexSearchResult>> SearchCandidatesAsync(string title, CancellationToken ct);

    /// <summary>
    /// Chapter number to volume number for one MangaDex entry. Where a chapter is tagged under several volumes the
    /// smallest wins, so the result does not depend on JSON ordering. A failed request yields an empty map.
    /// </summary>
    Task<Dictionary<string, int>> GetVolumeMapAsync(string mangaDexId, VolumeLanguages languages, CancellationToken ct);
}
