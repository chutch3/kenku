using API.LibraryServers.Interfaces;
using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace API.Schema.LibraryContext.LibraryConnectors;

/// <summary>A configured external library server; talking to it is done by its <see cref="LibraryServers.Interfaces.ILibraryServerClient"/>.</summary>
[PrimaryKey("Key")]
public class LibraryConnector : Identifiable
{
    public LibraryType LibraryType { get; init; }
    [StringLength(256)] [Url] public string BaseUrl { get; init; }
    [StringLength(256)] public string Auth { get; init; }

    public LibraryConnector(LibraryType libraryType, string baseUrl, string auth)
    {
        LibraryType = libraryType;
        BaseUrl = baseUrl.TrimEnd('/', ' ');
        Auth = auth;
    }

    /// <summary>
    /// EF CORE ONLY!!!!
    /// </summary>
    internal LibraryConnector(string key, LibraryType libraryType, string baseUrl, string auth)
        : base(key)
    {
        LibraryType = libraryType;
        BaseUrl = baseUrl;
        Auth = auth;
    }

    public override string ToString() => $"{base.ToString()} {LibraryType} {BaseUrl}";
}
