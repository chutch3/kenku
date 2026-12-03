namespace API.Torrents;

/// <summary>A user-chosen download URL from <see cref="Torrents.DownloadOptionsResponse"/>.</summary>
public record PinnedDownloadRequest(string Url);
