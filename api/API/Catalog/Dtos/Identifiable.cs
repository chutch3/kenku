using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using API;

namespace API.Catalog.Dtos;

/// <summary>
/// <see cref="API.Schema.Identifiable"/>
/// </summary>
public record Identifiable(string Key)
{
    /// <summary>
    /// Unique Identifier of the DTO
    /// </summary>
    [Required]
    [Description("Unique Identifier of the DTO")]
    [StringLength(TokenGen.MaximumLength, MinimumLength = TokenGen.MinimumLength)]
    public string Key { get; init; } = Key;
}