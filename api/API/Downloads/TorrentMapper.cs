namespace API.Downloads;

public static class TorrentMapper
{
    public static TorrentResponse ToDto(this DownloadEntry e) => e.Status switch
    {
        DownloadStatus.Completed => new(e.Name, e.Tag, "completed", e.Progress, e.Seeders, null),
        DownloadStatus.Errored err => new(e.Name, e.Tag, "errored", e.Progress, e.Seeders, err.Reason),
        _ => new(e.Name, e.Tag, "downloading", e.Progress, e.Seeders, null),
    };
}
