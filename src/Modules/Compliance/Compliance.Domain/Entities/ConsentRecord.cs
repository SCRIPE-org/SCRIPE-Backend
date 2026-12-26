using System.ComponentModel.DataAnnotations;
using Compliance.Domain.Enums;

namespace Compliance.Domain.Entities;

/// <summary>
/// Append-only consent ledger. Every consent grant or withdrawal is a new immutable row.
/// NEVER updated or deleted — forms the legal audit trail.
/// Base class: Entity (not AuditableEntity) to prevent soft-delete or UpdatedAt confusion.
/// </summary>
public class ConsentRecord : AuditableEntity<Guid>
{
    public Guid TenantId { get; set; }

    /// <summary>Whether this is a User or CustomerAccount data subject.</summary>
    public SubjectType SubjectType { get; set; }

    /// <summary>ID of the User or CustomerAccount — NOT a FK (cross-module reference).</summary>
    public Guid SubjectId { get; set; }

    public Guid PurposeId { get; set; }

    /// <summary>Whether the subject granted or withdrew consent for this purpose.</summary>
    public ConsentAction Action { get; set; }

    /// <summary>Version of the privacy policy/terms at the time of consent.</summary>
    [MaxLength(50)]
    public string ConsentVersion { get; set; } = "v1.0";

    /// <summary>IP address at time of consent (may be null for system-recorded events).</summary>
    [Core.Domain.Abstractions.AuditRedacted]
    [MaxLength(100)]
    public string? IpAddress { get; set; }

    /// <summary>User-agent string at time of consent.</summary>
    [Core.Domain.Abstractions.AuditRedacted]
    [MaxLength(500)]
    public string? UserAgent { get; set; }

    /// <summary>Legal basis claimed for this consent record.</summary>
    [MaxLength(50)]
    public string RegulationBasis { get; set; } = "consent";

    /// <summary>How the consent was collected: "signup", "settings", "re-consent-prompt", "admin", "api".</summary>
    [MaxLength(50)]
    public string CollectionMethod { get; set; } = "signup";

    /// <summary>UTC timestamp of this consent event. Immutable once set.</summary>
    public DateTime RecordedAt { get; set; } = DateTime.UtcNow;

    // Navigation
    public virtual ConsentPurpose Purpose { get; set; } = null!;
}
