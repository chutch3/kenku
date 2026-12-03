using System.Text.Json;
using API.Platform;
using API.Settings;
using API;
using API.Torrents.Indexers;
using API.Torrents;

namespace API.Tests.Unit.Settings;

public class SettingsMapperTests : IDisposable
{
    private readonly string _tmpDir = Path.Combine(Path.GetTempPath(), $"SettingsMapperTest_{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_tmpDir))
            Directory.Delete(_tmpDir, true);
    }

    private KenkuSettings Settings() => new() { AppData = _tmpDir };

    [Fact]
    public void ToDto_NeverSerializesACredential()
    {
        KenkuSettings settings = Settings();
        settings.MetronUsername = "metron-user";
        settings.MetronPassword = "metron-password";
        settings.SyncedIndexers.Add(new SyncedIndexerConfig(1, "Nyaa", "http://p/1/api", "synced-indexer-key", [7030], "torrent", true));
        settings.ManualIndexers.Add(new ManualIndexerConfig("Manual", "http://m/api", "manual-indexer-key", [7030]));
        settings.DownloadClients.Add(new DownloadClientConfig(1, "qbit", DownloadClientType.QBittorrent, "http://qbit", "admin", "qbit-password", "comics", true, 1));

        string json = JsonSerializer.Serialize(settings.ToDto(new IndexerCooldown(new SystemClock())));

        foreach (string secret in new[] { "metron-password", "synced-indexer-key", "manual-indexer-key", "qbit-password" })
            Assert.DoesNotContain(secret, json);
    }

    [Fact]
    public void ToDto_IncludesTheApiKeyTheUiDisplays()
    {
        KenkuSettings settings = Settings();

        Assert.Equal(settings.ApiKey, settings.ToDto(new IndexerCooldown(new SystemClock())).ApiKey);
    }

    [Fact]
    public void ToDto_ReportsMetronAsConfiguredOnlyWithAUsername()
    {
        KenkuSettings settings = Settings();
        IndexerCooldown cooldowns = new(new SystemClock());

        settings.MetronUsername = "";
        Assert.False(settings.ToDto(cooldowns).MetronConfigured);

        settings.MetronUsername = "someone";
        Assert.True(settings.ToDto(cooldowns).MetronConfigured);
    }

    [Fact]
    public void ToDto_ShowsAnIndexersActiveCooldown()
    {
        KenkuSettings settings = Settings();
        settings.ManualIndexers.Add(new ManualIndexerConfig("Manual", "http://m/api", "key", [7030]));
        IndexerCooldown cooldowns = new(new SystemClock());
        cooldowns.RecordRateLimited("Manual", TimeSpan.FromMinutes(5));

        Assert.NotNull(settings.ToDto(cooldowns).ManualIndexers.Single().CooldownUntil);
    }
}
