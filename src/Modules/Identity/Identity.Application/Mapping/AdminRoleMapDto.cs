using AstraFlow.Mapper;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// Compile-time source-generated DTO projection for <see cref="AdminRole"/> records.
/// </summary>
public sealed class AdminRoleMapDto
{
    /// <summary>Gets or sets the encrypted role identifier.</summary>
    public string RoleId { get; set; } = string.Empty;

    /// <summary>Gets or sets the English role display name.</summary>
    public string RoleNameEn { get; set; } = string.Empty;

    /// <summary>Gets or sets the Arabic role display name.</summary>
    public string RoleNameAr { get; set; } = string.Empty;

    /// <summary>Gets or sets the role code.</summary>
    public string RoleCode { get; set; } = string.Empty;

    /// <summary>Gets or sets the encrypted tenant identifier.</summary>
    public string? TenantId { get; set; }

    /// <summary>Gets or sets the tenant display name.</summary>
    public string? TenantName { get; set; }

    /// <summary>Gets or sets whether the role inherits to child tenants.</summary>
    public bool InheritToChildren { get; set; }

    /// <summary>Gets or sets the optional UTC expiration timestamp.</summary>
    [AstraValueConverter(typeof(AdminRoleMaps), nameof(AdminRoleMaps.IdentityNullableDateTime))]
    public DateTime? ExpiresAt { get; set; }

    /// <summary>Gets or sets whether this role confers tenant-level super admin status.</summary>
    public bool IsTenantSuperAdmin { get; set; }

    /// <summary>Gets or sets the role priority rank.</summary>
    public int Priority { get; set; }

    /// <summary>Gets or sets whether direct permission edits on this role are locked.</summary>
    public bool IsPermissionLocked { get; set; }
}
