namespace API.Sources.Wikipedia;

/// <summary>What the volume code needs from Wikipedia's chapter-list pages.</summary>
public interface IWikipediaClient
{
    /// <summary>
    /// Chapter number to volume number from the series' "List of … chapters" page. A missing page, an
    /// unexpected layout or a failed request all yield an empty map.
    /// </summary>
    Task<IReadOnlyDictionary<string, int>> GetVolumeMapAsync(string seriesName, CancellationToken ct);
}
