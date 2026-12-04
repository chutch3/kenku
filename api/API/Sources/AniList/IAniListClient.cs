using API.Discovery;

namespace API.Sources.AniList;

/// <summary>Owned seam for AniList's public GraphQL API (no key required).</summary>
public interface IAniListClient
{
    Task<List<DiscoveryEntry>> GetMangaListAsync(AniListShelf shelf, int limit, CancellationToken ct);

    /// <summary>Searches AniList for manga matching a title, for matching a series to its AniList entry. A failed request yields no results.</summary>
    Task<List<AniListSearchResult>> SearchAsync(string title, CancellationToken cancellationToken = default);
}

/// <summary>
/// Raw result from AniList search, before scoring.
/// </summary>
public class AniListSearchResult
{
    public int AniListId { get; init; }
    public string Title { get; init; } = null!;
    public string? Author { get; init; }
    public int? ChapterCount { get; init; }
    public int? VolumeCount { get; init; }
}
