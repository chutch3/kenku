using log4net;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using API;
using API.Torrents;
using API.Torrents.Indexers;
using API.Sources;

namespace API.Tests.Unit.Torrents;

/// <summary>
/// The torrent module registers itself: the feature is gated by <see cref="KenkuSettings.TorrentEnabled"/> (when
/// off, the torrent search source and acquisition path aren't registered at all, so torrents simply don't
/// exist) and the acquisition path, with its reconcilers, by a configured download client.
/// </summary>
public class TorrentRegistrationTests
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(TorrentRegistrationTests));

    private static KenkuSettings Settings(bool torrentEnabled) => new()
    {
        AppData = Path.Combine(Path.GetTempPath(), "kenku-tap-" + Guid.NewGuid().ToString("N")),
        TorrentEnabled = torrentEnabled,
    };

    [Fact]
    public void WhenTorrentDisabled_RegistersNoTorrentSeriesSource()
    {
        var services = new ServiceCollection();
        services.AddTorrents(Settings(false), Log);
        Assert.DoesNotContain(services, d => d.ServiceType == typeof(SeriesSource));
    }

    [Fact]
    public void WhenTorrentEnabled_RegistersTheTorrentSeriesSource()
    {
        var services = new ServiceCollection();
        services.AddTorrents(Settings(true), Log);
        Assert.Contains(services, d => d.ServiceType == typeof(SeriesSource));
    }

    [Fact]
    public void IndexerCooldown_IsRegistered_EvenWhenTorrentDisabled()
    {
        // The Settings endpoint injects IndexerCooldown regardless of the torrent feature, so the master
        // gate must NOT skip it — otherwise GET /v2/Settings 500s with torrents off (the default).
        var services = new ServiceCollection();
        services.AddTorrents(Settings(false), Log);
        Assert.Contains(services, d => d.ServiceType == typeof(IndexerCooldown));
    }

    private static KenkuSettings WithDownloadClient()
    {
        KenkuSettings settings = Settings(true);
        settings.DownloadClients.Add(new DownloadClientConfig(1, "qbit", DownloadClientType.QBittorrent, "http://qbit", null, null, null, true, 1));
        return settings;
    }

    [Fact]
    public void WithADownloadClient_RegistersTheAcquisitionPathAndItsReconcilers()
    {
        var services = new ServiceCollection();
        services.AddTorrents(WithDownloadClient(), Log);

        Assert.Contains(services, d => d.ServiceType == typeof(IDownloadClient));
        Assert.Contains(services, d => d.ServiceType == typeof(TorrentDownloadReconciler));
        Assert.Contains(services, d => d.ServiceType == typeof(TorrentCompletionReconciler));
        Assert.Contains(services, d => d.ServiceType == typeof(TorrentFinalizationService));
    }

    [Fact]
    public void WithoutADownloadClient_RegistersTheSearchPathButNoAcquisition()
    {
        var services = new ServiceCollection();
        services.AddTorrents(Settings(true), Log);

        Assert.Contains(services, d => d.ServiceType == typeof(SeriesSource));
        Assert.DoesNotContain(services, d => d.ServiceType == typeof(IDownloadClient));
        Assert.DoesNotContain(services, d => d.ServiceType == typeof(TorrentDownloadReconciler));
        Assert.DoesNotContain(services, d => d.ServiceType == typeof(TorrentFinalizationService));
    }

    [Fact]
    public void WhenTorrentDisabled_RegistersNoTorrentReconcilerOrService()
    {
        var services = new ServiceCollection();
        services.AddTorrents(Settings(false), Log);

        Assert.DoesNotContain(services, d => d.ServiceType == typeof(TorrentDownloadReconciler));
        Assert.DoesNotContain(services, d => d.ServiceType == typeof(TorrentFinalizationService));
    }
}
