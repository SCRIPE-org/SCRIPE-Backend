using Identity.Application.DTOs.Role;
using Identity.Domain.Entities;

namespace Identity.Application.Mapping;

/// <summary>
/// Flat Role projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// </summary>
public sealed class RoleMapModel
{
    /// <summary>Gets or sets the encrypted role identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the English role display name.</summary>
    public string NameEn { get; set; } = string.Empty;

    /// <summary>Gets or sets the Arabic role display name.</summary>
    public string NameAr { get; set; } = string.Empty;

    /// <summary>Gets or sets the unique role code.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Gets or sets the English role description.</summary>
    public string? DescriptionEn { get; set; }

    /// <summary>Gets or sets the Arabic role description.</summary>
    public string? DescriptionAr { get; set; }

    /// <summary>Gets or sets the encrypted owning tenant identifier.</summary>
    public string? TenantId { get; set; }

    /// <summary>Gets or sets the owning tenant name.</summary>
    public string? TenantName { get; set; }

    /// <summary>Gets or sets whether the role is a built-in system role.</summary>
    public bool IsSystem { get; set; }

    /// <summary>Gets or sets the role priority rank.</summary>
    public int Priority { get; set; }

    /// <summary>Gets or sets whether the role is currently active.</summary>
    public bool IsActive { get; set; }

    /// <summary>Gets or sets the UTC creation timestamp.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>Gets or sets the role permission response entries.</summary>
    public IReadOnlyList<RolePermissionResponse> Permissions { get; set; } = [];

    /// <summary>Gets or sets the assigned English group names.</summary>
    public IReadOnlyList<string> GroupNamesEn { get; set; } = [];

    /// <summary>Gets or sets the assigned Arabic group names.</summary>
    public IReadOnlyList<string> GroupNamesAr { get; set; } = [];

    /// <summary>Gets or sets the structured startup landing target token.</summary>
    public string? DefaultLandingTarget { get; set; }

    /// <summary>Gets or sets whether non-Super-Admin holders are routed to the landing target at startup.</summary>
    public bool IsLandingEnforced { get; set; }

    /// <summary>Gets or sets the optimistic concurrency token.</summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>Gets or sets whether this role is a built-in tenant super admin role.</summary>
    public bool IsTenantSuperAdmin { get; set; }

    /// <summary>Gets or sets whether direct permission edits on this role are locked.</summary>
    public bool IsPermissionLocked { get; set; }
}
