using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace API.Catalog.Dtos;

/// <summary>
/// The <see cref="API.Schema.SeriesContext.Author"/> DTO
/// </summary>
public sealed record Author(string Key, string Name) : Identifiable(Key)
{
    /// <summary>
    /// Name of the Author.
    /// </summary>
    [Required]
    [Description("Name of the Author.")]
    public string Name { get; init; } = Name;

    public static Author From(API.Schema.SeriesContext.Author a) => new(a.Key, a.AuthorName);
}