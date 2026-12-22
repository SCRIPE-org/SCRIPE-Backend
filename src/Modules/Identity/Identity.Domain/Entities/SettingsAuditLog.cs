using System.ComponentModel.DataAnnotations;
using Core.Domain.Primitives;

namespace Identity.Domain.Entities;

/// <summary>
/// Append-only audit log for tenant settings changes.
/// Tracks who changed what, when, with full before/after snapshots.
/// Used for version history, rollback, and compliance auditing.
/// Cannot be modified or deleted by any admin.
/// </summary>
public class SettingsAuditLog : AuditableEntity<Guid>
{
    /// <summary>
    /// The tenant whose settings were changed. Null for system-level changes.
    /// </summary>
    public Guid? TenantId { get; set; }

    /// <summary>
    /// The admin who made the change.
    /// </summary>
    public Guid ChangedByAdminId { get; set; }

    /// <summary>
    /// Type of change: "publish", "rollback", "safe-mode-on", "safe-mode-off", "draft-discard".
    /// </summary>
    [Required]
    [MaxLength(50)]
    public string ChangeType { get; set; } = null!;

    /// <summary>
    /// Full snapshot of settings before the change (for rollback).
    /// Versioned JSON — may need migration if rolling back to old schema.
    /// </summary>
    public string? PreviousValueJson { get; set; }

    /// <summary>
    /// Full snapshot of settings after the change.
    /// </summary>
    public string? NewValueJson { get; set; }

    /// <summary>
    /// The SettingsVersion at the time of this change.
    /// Monotonically increasing — each publish increments.
    /// </summary>
    public int VersionNumber { get; set; }

    /// <summary>
    /// When the change was made.
    /// </summary>
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;

    // Navigation
    /// <summary>Navigation property to the affected tenant, or null for platform settings.</summary>
    public virtual Tenant? Tenant { get; set; }

    /// <summary>Navigation property to the administrator who made the change.</summary>
    public virtual global::Identity.Domain.Entities.User? ChangedByAdmin { get; set; }
}
