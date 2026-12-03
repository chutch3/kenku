using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using API.Platform;

namespace API.Catalog.Dtos;


/// <summary>
/// <see cref="API.Schema.SeriesContext.Link"/> DTO
/// </summary>
public sealed record Link(string Key, string Provider, string Url) : Identifiable(Key)
{
    /// <summary>
    /// Name of the Provider
    /// </summary>
    [Required]
    [Description("Name of the Provider")]
    public string Provider { get; init; } = Provider;
    
    /// <summary>
    /// Url
    /// </summary>
    [Required]
    [Description("Url")]
    public string Url { get; init; } = Url;
}