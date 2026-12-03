
using API;
using API.Torrents;
using API.Torrents.Indexers;

namespace API.Settings;

public static class SettingsMapper
{
    /// <summary>Leaves out every credential (download-client passwords, indexer API keys, the Metron password).</summary>
    public static SettingsResponse ToDto(this KenkuSettings s, IndexerCooldown cooldowns) => new(
        s.ApiKey,
        !string.IsNullOrWhiteSpace(s.MetronUsername),
        s.TorrentEnabled,
        s.DiscoveryGenres,
        s.DiscoveryFeeds,
        s.DiscoveryRails,
        s.SnapshotSyncedIndexers()
            .Select(i => new SyncedIndexerResponse(i.Id, i.Name, i.Url, i.Categories, i.Protocol, i.Enabled,
                cooldowns.CooldownUntil(i.Name)))
            .ToList(),
        s.SnapshotManualIndexers()
            .Select(i => new ManualIndexerResponse(i.Name, i.Url, i.Categories, cooldowns.CooldownUntil(i.Name)))
            .ToList(),
        s.SnapshotDownloadClients()
            .Select(c => new DownloadClientResponse(c.Id, c.Name, c.Type, c.BaseUrl, c.Username, c.Category, c.Enabled, c.Priority))
            .ToList());
}
