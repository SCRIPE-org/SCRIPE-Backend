using AstraFlow.Mapper;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// Compile-time source-generated DTO projection for <see cref="RolePermission"/> records.
/// </summary>
public sealed class RolePermissionMapDto
{
    /// <summary>Gets or sets the encrypted permission identifier.</summary>
    public string PermissionId { get; set; } = string.Empty;

    /// <summary>Gets or sets the permission code string.</summary>
    public string PermissionCode { get; set; } = string.Empty;

    /// <summary>Gets or sets the English permission description.</summary>
    public string? DescriptionEn { get; set; }

    /// <summary>Gets or sets the Arabic permission description.</summary>
    public string? DescriptionAr { get; set; }

    /// <summary>Gets or sets the granted scope name.</summary>
    public string Scope { get; set; } = string.Empty;

    /// <summary>Gets or sets the intra-tenant record scope (Option D Axis 2).</summary>
    public string? RecordScope { get; set; }

    /// <summary>Gets or sets the restricted field names for the grant.</summary>
    [AstraValueConverter(typeof(RoleMaps), nameof(RoleMaps.IdentityStrings))]
    public IReadOnlyList<string> RestrictedFields { get; set; } = [];
}
