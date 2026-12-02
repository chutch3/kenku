using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using API.Catalog.Dtos;

namespace API.Library.Dtos;

public sealed record FileLibrary(string Key, string BasePath, string LibraryName) : Identifiable(Key)
{
    /// <summary>
    /// The directory Path of the library
    /// </summary>
    [Required]
    [Description("The directory Path of the library")]
    public string BasePath { get; internal set; } = BasePath;

    /// <summary>
    /// The Name of the library
    /// </summary>
    [Required]
    [Description("The Name of the library")]
    public string LibraryName { get; internal set; } = LibraryName;

    public static FileLibrary From(Schema.SeriesContext.FileLibrary f) => new(f.Key, f.BasePath, f.LibraryName);
}