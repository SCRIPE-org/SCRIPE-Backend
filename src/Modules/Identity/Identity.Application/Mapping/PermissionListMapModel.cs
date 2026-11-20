using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// Flat Permission list projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// </summary>
public sealed class PermissionListMapModel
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
