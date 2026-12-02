using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// Flat Role summary list projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// </summary>
public sealed class RoleListMapModel
{
    /// <summary>Gets or sets the encrypted role identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the English role display name.</summary>
    public string NameEn { get; set; } = string.Empty;

    /// <summary>Gets or sets the unique role code.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Gets or sets the owning tenant name.</summary>
    public string? TenantName { get; set; }

    /// <summary>Gets or sets whether the role is a built-in system role.</summary>
    public bool IsSystem { get; set; }

    /// <summary>Gets or sets the count of assigned permissions.</summary>
    public int PermissionCount { get; set; }
}
