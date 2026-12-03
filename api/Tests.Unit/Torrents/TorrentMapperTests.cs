


using API.Torrents;

namespace API.Tests.Unit.Torrents;

public class TorrentMapperTests
{
    [Fact]
    public void Completed_IsReportedWithoutAnError()
    {
        TorrentResponse dto = new DownloadEntry("tag", "Saga 060", new DownloadStatus.Completed("/d"), 1.0, 3).ToDto();

        Assert.Equal("completed", dto.State);
        Assert.Null(dto.Error);
        Assert.Equal(("Saga 060", "tag", 1.0, 3), (dto.Name, dto.Tag, dto.Progress, dto.Seeders));
    }

    [Fact]
    public void Errored_CarriesTheReason()
    {
        TorrentResponse dto = new DownloadEntry("tag", "Saga 061", new DownloadStatus.Errored("missingFiles"), 0.1, 0).ToDto();

        Assert.Equal("errored", dto.State);
        Assert.Equal("missingFiles", dto.Error);
    }

    [Fact]
    public void AnythingElse_IsDownloading()
    {
        TorrentResponse dto = new DownloadEntry("tag", "Saga 062", new DownloadStatus.Downloading(0.42), 0.42, 12).ToDto();

        Assert.Equal("downloading", dto.State);
        Assert.Null(dto.Error);
        Assert.Equal(0.42, dto.Progress);
    }
}
