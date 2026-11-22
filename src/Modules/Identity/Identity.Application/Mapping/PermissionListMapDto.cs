using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// Compile-time source-generated DTO projection for <see cref="Permission"/> list items.
/// </summary>
public sealed class PermissionListMapDto
{
    /// <summary>Gets or sets the encrypted permission identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the composite permission code.</summary>
    public string PermissionCode { get; set; } = string.Empty;

    /// <summary>Gets or sets the English permission description.</summary>
    public string? DescriptionEn { get; set; }

    /// <summary>Gets or sets the Arabic permission description.</summary>
    public string? DescriptionAr { get; set; }

    /// <summary>Gets or sets the permission category.</summary>
    public string? Category { get; set; }
}
