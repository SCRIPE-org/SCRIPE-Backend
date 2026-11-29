using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Core.Domain.Abstractions;
using Identity.Domain.Enums;

namespace Identity.Domain.Entities;

/// <summary>
/// Tenant entity - PURE DATA CLASS.
/// Represents a hierarchical organization unit (company, branch, department).
/// </summary>
public class Tenant : AuditableEntity<Guid>, IConcurrencyAwareEntity
{
    /// <summary>Human-readable display name of the tenant.</summary>
    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = null!;

    /// <summary>Unique tenant slug/code used in URLs and subdomains.</summary>
    [Required]
    [MaxLength(100)]
    public string Code { get; set; } = null!;

    /// <summary>Classification distinguishing customer tenants from internal company workspaces.</summary>
    public TenantKind Kind { get; set; } = TenantKind.Customer;

    /// <summary>Indicates whether this tenant is an internal company workspace.</summary>
    [NotMapped]
    public bool IsInternal => Kind == TenantKind.Internal;

    /// <summary>Optional parent tenant ID in an organizational hierarchy.</summary>
    public Guid? ParentTenantId { get; set; }

    /// <summary>Depth level in the tenant hierarchy (0 = root).</summary>
    public int HierarchyLevel { get; set; }

    /// <summary>Materialized ancestor path in the hierarchy tree.</summary>
    [MaxLength(1000)]
    public string HierarchyPath { get; set; } = "/";

    /// <summary>Optional tenant description.</summary>
    [MaxLength(500)]
    public string? Description { get; set; }

    /// <summary>Optional physical street address of the tenant organization.</summary>
    [AuditRedacted]
    [MaxLength(500)]
    public string? Address { get; set; }

    // ===== GEOGRAPHIC LOCATION & TIMEZONE (APPROACH 1) =====
    /// <summary>ISO 3166-1 alpha-2 country code (e.g. "EG", "SA", "AE", "GB").</summary>
    [MaxLength(2)]
    public string? CountryCode { get; set; }

    /// <summary>IANA time zone identifier (e.g. "Africa/Cairo", "Asia/Riyadh").</summary>
    [MaxLength(50)]
    public string? TimeZone { get; set; }

    // ===== SUBSCRIPTION STATUS (CACHED FROM ENTITLEMENTS) =====
    /// <summary>Cached name of the tenant's active commercial edition.</summary>
    [MaxLength(100)]
    public string? EditionName { get; set; }

    /// <summary>UTC end date of the current cached edition subscription.</summary>
    public DateTime? EditionEndDate { get; set; }

    // ===== SUSPENSION =====
    /// <summary>Whether the tenant is suspended (e.g. subscription expired).</summary>
    public bool IsSuspended { get; set; }

    /// <summary>Type of suspension: "Suspended" or "Canceled".</summary>
    [MaxLength(50)]
    public string? SuspensionType { get; set; }

    /// <summary>Human-readable reason for suspension.</summary>
    [MaxLength(500)]
    public string? SuspensionReason { get; set; }

    /// <summary>Marks the tenant as suspended with the given reason.</summary>
    public void Suspend(string reason, string type = "Suspended")
    {
        IsSuspended = true;
        SuspensionType = type;
        SuspensionReason = reason;
    }

    /// <summary>Reactivates a previously suspended tenant.</summary>
    public void Reactivate()
    {
        IsSuspended = false;
        SuspensionType = null;
        SuspensionReason = null;
    }

    // Navigation
    /// <summary>Parent tenant in the organizational hierarchy.</summary>
    public virtual Tenant? ParentTenant { get; set; }

    /// <summary>Direct child tenants in the organizational hierarchy.</summary>
    public virtual ICollection<Tenant> ChildTenants { get; set; } = [];

    /// <summary>Roles scoped to this tenant.</summary>
    public virtual ICollection<Role> Roles { get; set; } = [];

    /// <summary>Admin role assignments within this tenant.</summary>
    public virtual ICollection<AdminRole> AdminRoles { get; set; } = [];

    /// <summary>Permission overrides granted to this tenant.</summary>
    public virtual ICollection<TenantPermission> TenantPermissions { get; set; } = [];

    /// <summary>User groups defined within this tenant.</summary>
    public virtual ICollection<UserGroup> UserGroups { get; set; } = [];

    /// <summary>Configurable branding and operational settings for this tenant.</summary>
    public virtual TenantSettings? Settings { get; set; }

    /// <summary>Custom and auto-generated domains linked to this tenant.</summary>
    public virtual ICollection<TenantDomain> Domains { get; set; } = [];

    /// <summary>
    /// Portable optimistic concurrency token across PostgreSQL, SQL Server, and Oracle.
    /// </summary>
    public byte[]? RowVersion { get; private set; } = Guid.NewGuid().ToByteArray();

    /// <summary>
    /// Advances the optimistic concurrency token on mutation.
    /// </summary>
    public void AdvanceRowVersion() => RowVersion = Guid.NewGuid().ToByteArray();
}
