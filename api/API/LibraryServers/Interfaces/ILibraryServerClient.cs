using API.Schema.LibraryContext.LibraryConnectors;

namespace API.LibraryServers.Interfaces;

/// <summary>Talks to one kind of external library server (<see cref="Type"/>) for a configured <see cref="LibraryConnector"/>.</summary>
public interface ILibraryServerClient
{
    LibraryType Type { get; }

    /// <summary>Asks the server to rescan its libraries so newly downloaded chapters show up.</summary>
    Task ScanLibrariesAsync(LibraryConnector connector, CancellationToken ct);

    /// <summary>Whether the server accepts the connector's credentials.</summary>
    Task<bool> TestAsync(LibraryConnector connector, CancellationToken ct);
}
