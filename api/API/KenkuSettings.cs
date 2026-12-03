using System.Runtime.InteropServices;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using API.Library;
using API.Library.Volumes;
using API.Search.Sources;

namespace API;

public class KenkuSettings
{
    private static string ComputeDefaultAppData() =>
        Environment.GetEnvironmentVariable("APP_DATA") ??
        (RuntimeInformation.IsOSPlatform(OSPlatform.Linux)
            ? (bool.Parse(Environment.GetEnvironmentVariable("DEBUG") ?? "false") ? "./debug" : "/usr/share")
            : Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));

    [JsonIgnore] private readonly object _listLock = new();

    // This property will be saved to and loaded from settings.json
    public string AppData { get; set; } = ComputeDefaultAppData();

    [JsonIgnore] public int Port => int.Parse(Environment.GetEnvironmentVariable("PORT") ?? "6531");
    [JsonIgnore] public bool Debug => bool.Parse(Environment.GetEnvironmentVariable("DEBUG") ?? "false");

    [JsonIgnore] public string WorkingDirectory => Path.Join(AppData, "kenku-api");
    [JsonIgnore] public string SettingsFilePath => Path.Join(WorkingDirectory, "settings.json");
    [JsonIgnore] public string LogFilePath => Path.Join(WorkingDirectory, "log", "Kenku.log");
    /// <summary>The log4net global property Log4Net.config.xml reads the log file path from.</summary>
    public const string LogFileProperty = "LogFile";
    [JsonIgnore] public string CoverImageCache => Path.Join(WorkingDirectory, "imageCache");
    [JsonIgnore] public string CoverImageCacheOriginal => Path.Join(CoverImageCache, "original");
    [JsonIgnore] public string CoverImageCacheLarge => Path.Join(CoverImageCache, "large");
    [JsonIgnore] public string CoverImageCacheMedium => Path.Join(CoverImageCache, "medium");
    [JsonIgnore] public string CoverImageCacheSmall => Path.Join(CoverImageCache, "small");

    public string DefaultDownloadLocation => Environment.GetEnvironmentVariable("DOWNLOAD_LOCATION") ?? (RuntimeInformation.IsOSPlatform(OSPlatform.Linux) ? "/Series" : Path.Join(Directory.GetCurrentDirectory(), "Series"));
    [JsonIgnore] internal static readonly string DefaultUserAgent = $"Kenku/2.0 ({Enum.GetName(Environment.OSVersion.Platform)}; {(Environment.Is64BitOperatingSystem ? "x64" : "")})";
    public string UserAgent { get; set; } = DefaultUserAgent;
    public int ImageCompression{ get; set; } = 40;
    public bool BlackWhiteImages { get; set; } = false;
    /// <summary>Master switch for the torrent feature (search + acquisition). Off by default until the
    /// download/import flow is properly designed. Applied at startup, so toggling it needs a restart.</summary>
    public bool TorrentEnabled { get; set; } = false;
    /// <summary>Endpoint of a request.get-compatible challenge solver (such as Byparr or FlareSolverr); empty disables it.</summary>
    public string ChallengeSolverUrl { get; set; } = Environment.GetEnvironmentVariable("CHALLENGE_SOLVER_URL") ?? string.Empty;

    /// <summary>Proxy the challenge solver should use for its own browser on each solve; empty leaves it to the solver.</summary>
    public string ChallengeSolverProxyUrl { get; set; } = Environment.GetEnvironmentVariable("CHALLENGE_SOLVER_PROXY_URL") ?? string.Empty;
    /// <summary>
    /// Placeholders:
    /// %M Obj Name
    /// %V Volume
    /// %C Chapter
    /// %T Title
    /// %A Author (first in list)
    /// %I Chapter Internal ID
    /// %i Obj Internal ID
    /// %Y Year (Obj)
    ///
    /// ?_(...) replace _ with a value from above:
    /// Everything inside the braces will only be added if the value of %_ is not null
    /// </summary>
    public string ChapterNamingScheme { get; set; } = "%M - ?V(Vol.%V )Ch.%C?T( - %T)";
    public int WorkCycleTimeoutMs { get; set; } = 20000;

    public string DownloadLanguage { get; set; } = "en";

    public int MaxConcurrentDownloads { get; set; } = (int)Math.Max(Environment.ProcessorCount * 0.75, 1); // Minimum of 1 Tasks, maximum of 0.75 per Core

    public int MaxConcurrentWorkers { get; set; } = Math.Max(Environment.ProcessorCount, 4); // Minimum of 4 Tasks, maximum of 1 per Core

    /// <summary>How many times a chapter download is attempted before it parks in NeedsAttention.</summary>
    public int DownloadMaxAttempts { get; set; } = 5;

    /// <summary>How long Succeeded/Cancelled jobs stay in the queue before pruning. Seeded from the
    /// COMPLETED_JOB_RETENTION_DAYS env var for fresh installs; runtime changes persist here.</summary>
    public int CompletedJobRetentionDays { get; set; } =
        int.Parse(Environment.GetEnvironmentVariable("COMPLETED_JOB_RETENTION_DAYS") ?? "3");

    public VolumeResolutionStrategy VolumeResolutionStrategy { get; set; } = VolumeResolutionStrategy.ExactThenGuess;

    public int VolumeResolutionParallelism { get; set; } = 3;

    public LibraryRefreshSetting LibraryRefreshSetting { get; set; } = LibraryRefreshSetting.AfterMangaFinished;

    public int RefreshLibraryWhileDownloadingEveryMinutes { get; set; } = 10;

    /// <summary>
    /// Explicit on/off choices for <see cref="API.Search.Sources.SeriesSource"/>s, by name. A source without an entry
    /// uses its <see cref="API.Search.Sources.SeriesSource.EnabledByDefault"/>.
    /// </summary>
    public Dictionary<string, bool> ConnectorEnabled { get; set; } = new();

    /// <summary>
    /// Origins permitted for browser CORS requests. Empty (the default) preserves the historical
    /// "allow any origin" behaviour; populate it to restrict the API to specific frontends.
    /// </summary>
    public string[] CorsAllowedOrigins { get; set; } = [];

    /// <summary>True when no explicit origins are configured, i.e. any origin is allowed.</summary>
    [JsonIgnore] public bool CorsAllowAnyOrigin => CorsAllowedOrigins.Length == 0;

    // ---------- Indexer (Prowlarr sync target) ----------
    // Indexers follow the *arr model: a list of Torznab/Newznab endpoints. You can ADD them by hand
    // (ManualIndexers) and/or let Prowlarr PUSH them in (SyncedIndexers below). Prowlarr is configured
    // to point at Kenku as a Mylar application and syncs the matching indexers into SyncedIndexers.

    /// <summary>Manually-configured Torznab/Newznab indexers.</summary>
    public List<API.Torrents.Indexers.ManualIndexerConfig> ManualIndexers { get; set; } = [];

    /// <summary>Indexers Prowlarr has pushed/synced into Kenku (source of truth lives in Prowlarr).</summary>
    public List<SyncedIndexerConfig> SyncedIndexers { get; set; } = [];

    /// <summary>Subreddits surfaced on the Discover page's feed rail.</summary>
    public List<string> DiscoveryFeeds { get; set; } = ["manga", "comicbooks"];

    /// <summary>AniList genre names that each get their own rail on the Discover page.</summary>
    public List<string> DiscoveryGenres { get; set; } = ["Action", "Romance"];
    /// <summary>Discover rails the user has turned OFF (a denylist of rail ids). Default empty ⇒ every
    /// rail shows, and any rail added later shows automatically. Inverse of <see cref="DiscoveryGenres"/>
    /// (an opt-in allowlist) because rails are default-on.</summary>
    public List<string> DiscoveryRails { get; set; } = [];

    /// <summary>
    /// Fallback comic category IDs for indexer searches, used ONLY for indexers that carry no
    /// categories of their own — an indexer's Prowlarr-synced / manually-configured categories take
    /// precedence (see <see cref="API.Torrents.Indexers.TorznabIndexer"/>). Default 8000 is the Newznab
    /// "Books" parent (the comics subcategory is 8030, and many trackers use their own IDs), so this
    /// is only a coarse last resort.
    /// </summary>
    public int[] IndexerComicCategories { get; set; } = [8000];

    /// <summary>API key Prowlarr uses to authenticate against Kenku's Mylar-emulating application endpoint.</summary>
    public string ApiKey { get; set; } = GenerateApiKey();

    /// <summary>128 bits of cryptographically-strong randomness as lowercase hex (a GUID is not designed as a secret).</summary>
    private static string GenerateApiKey() =>
        System.Security.Cryptography.RandomNumberGenerator.GetHexString(32, lowercase: true);

    /// <summary>True when at least one indexer source (manual or Prowlarr-synced) is configured.</summary>
    [JsonIgnore] public bool IndexerConfigured => ManualIndexers.Count > 0 || SyncedIndexers.Count > 0;

    // ---------- Download clients (qBittorrent, ...) ----------
    /// <summary>User-configurable download clients. The lowest-Priority enabled client is used.</summary>
    public List<DownloadClientConfig> DownloadClients { get; set; } = [];

    /// <summary>Directory the torrent client downloads into; the completion worker moves files out of here.</summary>
    [JsonIgnore] public string TorrentStagingDirectory => Path.Join(WorkingDirectory, "torrent-staging");

    [JsonIgnore] public bool AnyDownloadClientConfigured => DownloadClients.Any(c => c.Enabled);

    // ---------- Metron metadata (metron.cloud) ----------
    /// <summary>Metron account username (HTTP Basic auth). Empty disables Metron lookups.</summary>
    public string MetronUsername { get; set; } = "";
    /// <summary>Metron account password (HTTP Basic auth). Persisted, but never returned by the API.</summary>
    public string MetronPassword { get; set; } = "";

    // ---------- Release selection (v1: simple scoring) ----------
    public int ReleaseMinSeeders { get; set; } = 2;
    public string[] ReleasePreferredTokens { get; set; } = ["cbz"];
    public string[] ReleaseBlockedTokens { get; set; } = ["cbr", "pdf"];

    public KenkuSettings()
    {
        // WorkingDirectory is created by the AppData setter when AppData is overridden
        // (e.g. via object initializer). For the default path it is created in Save().
    }

    public static KenkuSettings Load()
    {
        // 1. Use the "Safety Net" logic to find where the file SHOULD be
        string discoveryPath = Path.Join(ComputeDefaultAppData(), "kenku-api", "settings.json");

        if (!File.Exists(discoveryPath))
        {
            var defaults = new KenkuSettings();
            // Defaults already has AppData set to _defaultAppData
            defaults.Save();
            return defaults;
        }

        // 2. Load the file. If the file has a different "AppData" inside it,
        // the json deserializer will overwrite the default value.
        var json = File.ReadAllText(discoveryPath);
        return FromJson(json) ?? new KenkuSettings();
    }

    /// <summary>Deserialize settings JSON. Collections REPLACE the in-code defaults rather than append
    /// to them — Newtonsoft otherwise reuses the initialized list (e.g. DiscoveryGenres = ["Action",
    /// "Romance"]) and merges the saved values in, which re-seeded those defaults on every restart.</summary>
    internal static KenkuSettings? FromJson(string json) =>
        JsonConvert.DeserializeObject<KenkuSettings>(json, new JsonSerializerSettings
        {
            ObjectCreationHandling = ObjectCreationHandling.Replace,
            Converters = { new StringEnumConverter() },
        });

    public void Save()
    {
        lock (this) // Good practice now that it's a shared reference in DI
        lock (_listLock) // Guard SyncedIndexers/DownloadClients against mutation while serializing
        {
            Directory.CreateDirectory(WorkingDirectory);
            File.WriteAllText(SettingsFilePath, JsonConvert.SerializeObject(this, Formatting.Indented, new StringEnumConverter()));
        }
    }

    public void SetUserAgent(string value)
    {
        this.UserAgent = value;
        Save();
    }

    public void UpdateImageCompression(int value)
    {
        this.ImageCompression = value;
        Save();
    }

    public void SetBlackWhiteImageEnabled(bool enabled)
    {
        this.BlackWhiteImages = enabled;
        Save();
    }

    public void SetTorrentEnabled(bool enabled)
    {
        this.TorrentEnabled = enabled;
        Save();
    }

    public void SetChapterNamingScheme(string scheme)
    {
        this.ChapterNamingScheme = scheme;
        Save();
    }

    public void SetChallengeSolverUrl(string url)
    {
        this.ChallengeSolverUrl = url;
        Save();
    }

    public void SetMetronCredentials(string username, string password)
    {
        this.MetronUsername = username;
        this.MetronPassword = password;
        Save();
    }



    public void RegenerateApiKey()
    {
        ApiKey = GenerateApiKey();
        Save();
    }

    public void AddOrUpdateSyncedIndexer(SyncedIndexerConfig config)
    {
        lock (_listLock)
        {
            int idx = SyncedIndexers.FindIndex(i =>
                string.Equals(i.Name, config.Name, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(i.Protocol, config.Protocol, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0)
                SyncedIndexers[idx] = config with { Id = SyncedIndexers[idx].Id };
            else
                SyncedIndexers.Add(config with { Id = NextId(SyncedIndexers.Select(x => x.Id)) });
        }
        Save();
    }

    public void RemoveSyncedIndexer(string name, string protocol)
    {
        lock (_listLock)
            SyncedIndexers.RemoveAll(i =>
                string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(i.Protocol, protocol, StringComparison.OrdinalIgnoreCase));
        Save();
    }

    /// <summary>Thread-safe snapshot of the synced indexers for concurrent reads.</summary>
    public SyncedIndexerConfig[] SnapshotSyncedIndexers()
    {
        lock (_listLock)
            return SyncedIndexers.ToArray();
    }

    public void AddOrUpdateManualIndexer(API.Torrents.Indexers.ManualIndexerConfig config)
    {
        lock (_listLock)
        {
            int idx = ManualIndexers.FindIndex(i => string.Equals(i.Name, config.Name, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0)
            {
                // The API key is redacted on read, so an edit may carry a blank key meaning "unchanged"
                // rather than "clear it". Preserve the stored secret unless a new non-blank value was supplied.
                string apiKey = string.IsNullOrEmpty(config.ApiKey) ? ManualIndexers[idx].ApiKey : config.ApiKey;
                ManualIndexers[idx] = config with { ApiKey = apiKey };
            }
            else
                ManualIndexers.Add(config);
        }
        Save();
    }

    public bool RemoveManualIndexer(string name)
    {
        int removed;
        lock (_listLock)
            removed = ManualIndexers.RemoveAll(i => string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase));
        if (removed > 0)
            Save();
        return removed > 0;
    }

    /// <summary>Thread-safe snapshot of the manual indexers for concurrent reads.</summary>
    public API.Torrents.Indexers.ManualIndexerConfig[] SnapshotManualIndexers()
    {
        lock (_listLock)
            return ManualIndexers.ToArray();
    }

    public int AddDownloadClient(DownloadClientConfig config)
    {
        int id;
        lock (_listLock)
        {
            id = NextId(DownloadClients.Select(c => c.Id));
            DownloadClients.Add(config with { Id = id });
        }
        Save();
        return id;
    }

    public bool UpdateDownloadClient(DownloadClientConfig config)
    {
        bool updated;
        lock (_listLock)
        {
            int idx = DownloadClients.FindIndex(c => c.Id == config.Id);
            updated = idx >= 0;
            if (updated)
            {
                // The password is redacted on the API read path, so an edit submitted by the UI may
                // carry a blank password meaning "unchanged" rather than "clear it". Preserve the
                // stored secret unless a new non-blank value was supplied.
                string? password = string.IsNullOrEmpty(config.Password)
                    ? DownloadClients[idx].Password
                    : config.Password;
                DownloadClients[idx] = config with { Password = password };
            }
        }
        if (updated)
            Save();
        return updated;
    }

    public bool RemoveDownloadClient(int id)
    {
        int removed;
        lock (_listLock)
            removed = DownloadClients.RemoveAll(c => c.Id == id);
        if (removed > 0)
            Save();
        return removed > 0;
    }

    /// <summary>Thread-safe snapshot of the download clients for concurrent reads.</summary>
    public DownloadClientConfig[] SnapshotDownloadClients()
    {
        lock (_listLock)
            return DownloadClients.ToArray();
    }

    private static int NextId(IEnumerable<int> ids)
    {
        int max = 0;
        foreach (int id in ids)
            if (id > max) max = id;
        return max + 1;
    }

    public void SetDownloadLanguage(string language)
    {
        this.DownloadLanguage = language;
        Save();
    }

    public void SetReleaseSelection(int minSeeders, string[] preferredTokens, string[] blockedTokens)
    {
        this.ReleaseMinSeeders = minSeeders;
        this.ReleasePreferredTokens = preferredTokens;
        this.ReleaseBlockedTokens = blockedTokens;
        Save();
    }

    public void SetDiscoveryGenres(List<string> genres)
    {
        this.DiscoveryGenres = genres;
        Save();
    }

    public void SetDiscoveryRails(List<string> disabledRailIds)
    {
        this.DiscoveryRails = disabledRailIds;
        Save();
    }

    public void SetDiscoveryFeeds(List<string> feeds)
    {
        this.DiscoveryFeeds = feeds;
        Save();
    }

    public void SetMaxConcurrentDownloads(int value)
    {
        this.MaxConcurrentDownloads = value;
        Save();
    }

    public void SetDownloadMaxAttempts(int value)
    {
        this.DownloadMaxAttempts = value;
        Save();
    }

    public void SetCompletedJobRetentionDays(int value)
    {
        this.CompletedJobRetentionDays = value;
        Save();
    }

    public void SetMaxConcurrentWorkers(int value)
    {
        this.MaxConcurrentWorkers = value;
        Save();
    }

    public void SetLibraryRefreshSetting(LibraryRefreshSetting setting)
    {
        this.LibraryRefreshSetting = setting;
        Save();
    }

    public void SetRefreshLibraryWhileDownloadingEveryMinutes(int value)
    {
        this.RefreshLibraryWhileDownloadingEveryMinutes = value;
        Save();
    }

    /// <summary>
    /// Persists the enabled/disabled state for a connector by name.
    /// </summary>
    public void SetConnectorEnabled(string connectorName, bool enabled)
    {
        ConnectorEnabled[connectorName] = enabled;
        Save();
    }

    /// <summary>
    /// Applies the persisted <see cref="ConnectorEnabled"/> choices to a collection of connector instances; a
    /// connector without a choice gets its own default. Call this once at startup after the DI container is built.
    /// </summary>
    public void ApplyConnectorChoices(IEnumerable<SeriesSource> connectors)
    {
        foreach (var connector in connectors)
            connector.Enabled = ConnectorEnabled.TryGetValue(connector.Name, out bool enabled) ? enabled : connector.EnabledByDefault;
    }
}

// These are the persistence models (written to settings.json by Newtonsoft). They carry secrets
// (ApiKey/Password); the API never returns them directly — SettingsController projects a secret-free
// response DTO instead. Keep secrets OUT of any type returned from a controller.
public record SyncedIndexerConfig(
    int Id,
    string Name,
    string Url,
    string ApiKey,
    int[] Categories,
    string Protocol,
    bool Enabled);

public record DownloadClientConfig(
    int Id,
    string Name,
    DownloadClientType Type,
    string BaseUrl,
    string? Username,
    string? Password,
    string? Category,
    bool Enabled,
    int Priority);

public enum DownloadClientType
{
    QBittorrent
}
