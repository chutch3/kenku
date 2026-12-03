using API.Library.Dtos;
using FileLibraryEntity = API.Schema.SeriesContext.FileLibrary;
using LibraryConnectorEntity = API.Schema.LibraryContext.LibraryConnectors.LibraryConnector;

namespace API.Library;

public static class LibraryMapper
{
    public static FileLibrary ToDto(this FileLibraryEntity f) => new(f.Key, f.BasePath, f.LibraryName);

    /// <summary>Leaves out the connector's credentials; they are never sent to clients.</summary>
    public static LibraryConnector ToDto(this LibraryConnectorEntity c) => new(c.Key, c.BaseUrl, c.LibraryType);
}
