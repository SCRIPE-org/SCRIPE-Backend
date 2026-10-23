using System.ComponentModel.DataAnnotations;
using Core.Domain.Abstractions;

namespace Identity.Domain.Entities;

/// <summary>
/// Tenant entity - PURE DATA CLASS.
/// Represents a hierarchical organization unit (company, branch, department).
/// </summary>
public class Tenant : AuditableEntity<Guid>
{
    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = null!;

    [Required]
    [MaxLength(100)]
    public string Code { get; set; } = null!;

    public Guid? ParentTenantId { get; set; }

    public int HierarchyLevel { get; set; }

    [MaxLength(1000)]
    public string HierarchyPath { get; set; } = "/";

    [MaxLength(500)]
    public string? Description { get; set; }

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
    [MaxLength(100)]
    public string? EditionName { get; set; }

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
    public virtual Tenant? ParentTenant { get; set; }
    public virtual ICollection<Tenant> ChildTenants { get; set; } = [];
    public virtual ICollection<Role> Roles { get; set; } = [];
    public virtual ICollection<AdminRole> AdminRoles { get; set; } = [];
    public virtual ICollection<TenantPermission> TenantPermissions { get; set; } = [];
    public virtual ICollection<UserGroup> UserGroups { get; set; } = [];
    public virtual TenantSettings? Settings { get; set; }
    public virtual ICollection<TenantDomain> Domains { get; set; } = [];
}
