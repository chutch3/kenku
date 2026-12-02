namespace API.Downloads;

/// <summary>A user-chosen download URL from <see cref="Downloads.DownloadOptionsResponse"/>.</summary>
public record PinnedDownloadRequest(string Url);
