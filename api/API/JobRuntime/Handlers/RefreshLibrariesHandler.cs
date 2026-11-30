using API.LibraryServers.Interfaces;
using API.LibraryServers;
using API.JobRuntime.Interfaces;
using API.Schema.JobsContext;
using API.Schema.LibraryContext;
using API.Schema.LibraryContext.LibraryConnectors;
using log4net;
using Microsoft.EntityFrameworkCore;

namespace API.JobRuntime.Handlers;

/// <summary>
/// Triggers a rescan on every configured external library connector (Kavita/Komga/...). Replaces the
/// RefreshLibrariesWorker; enqueued by <see cref="API.Services.ChapterDownloadService"/> after a download
/// per the user's <see cref="API.Workers.LibraryRefreshSetting"/>.
/// </summary>
public class RefreshLibrariesHandler(LibraryContext libraryContext, IEnumerable<ILibraryServerClient> clients) : IJobHandler
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(RefreshLibrariesHandler));

    public const string Type = "RefreshLibraries";

    /// <summary>When libraries were last refreshed — drives the WhileDownloading debounce.</summary>
    public static DateTime LastRefresh { get; set; } = DateTime.UnixEpoch;

    public async Task ExecuteAsync(Job job, CancellationToken ct)
    {
        Log.Debug("Refreshing libraries...");
        LastRefresh = DateTime.UtcNow;
        foreach (LibraryConnector connector in await libraryContext.LibraryConnectors.ToListAsync(ct))
            await clients.Single(c => c.Type == connector.LibraryType).ScanLibrariesAsync(connector, ct);
        Log.Debug("Libraries Refreshed...");
    }
}
