using System.ComponentModel.DataAnnotations;
using Compliance.Domain.Enums;

namespace Compliance.Domain.Entities;

/// <summary>
/// Append-only audit trail of DSR status transitions.
/// Every time a DSR moves to a new status, a new row is inserted — never updated.
/// </summary>
public class DsrStatusHistory : AuditableEntity<Guid>
{
    public Guid DataSubjectRequestId { get; set; }

    /// <summary>Denormalized tenant identifier (mirrors parent <see cref="DataSubjectRequest.TenantId"/>) for direct Row-Level Security enforcement.</summary>
    public Guid? TenantId { get; set; }

    public DsrStatus FromStatus { get; set; }

    public DsrStatus ToStatus { get; set; }

    /// <summary>Operational user who triggered this transition. Null for system-triggered transitions.</summary>
    public Guid? ChangedByUserId { get; set; }

    [Core.Domain.Abstractions.AuditRedacted]
    [MaxLength(1000)]
    public new string? Notes { get; set; }

    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;

    // Navigation
    public virtual DataSubjectRequest DataSubjectRequest { get; set; } = null!;
}
