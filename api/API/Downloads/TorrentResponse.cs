
namespace API.Downloads;

/// <summary>One download as the torrent client reports it, for the activity page.</summary>
public record TorrentResponse(string Name, string Tag, string State, double Progress, int Seeders, string? Error);
