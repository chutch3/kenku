namespace API.Chapters.Acquisition;

/// <summary>A user-chosen download URL from <see cref="DownloadOptionsResponse"/>.</summary>
public record PinnedDownloadRequest(string Url);
