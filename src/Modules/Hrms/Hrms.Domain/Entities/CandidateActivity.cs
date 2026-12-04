using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Hrms.Domain.Enums;

namespace Hrms.Domain.Entities;

/// <summary>
/// Immutable recruitment timeline activity entry for a candidate.
/// </summary>
public class CandidateActivity : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public Guid CandidateId { get; set; }

    public virtual Candidate Candidate { get; set; } = null!;

    public string ActivityType { get; set; } = string.Empty;

    public CandidateStatus? PreviousStatus { get; set; }

    public CandidateStatus? NewStatus { get; set; }

    public string Summary { get; set; } = string.Empty;

    public string? Details { get; set; }

    public Guid? PerformedByUserId { get; set; }

    public string? PerformedByName { get; set; }

    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
}
