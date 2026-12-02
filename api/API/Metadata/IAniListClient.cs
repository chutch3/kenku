using API.Discovery;

namespace API.Metadata;

/// <summary>Owned seam for AniList's public GraphQL API (no key required).</summary>
public interface IAniListClient
{
    Task<List<DiscoveryEntry>> GetMangaListAsync(AniListShelf shelf, int limit, CancellationToken ct);
}
