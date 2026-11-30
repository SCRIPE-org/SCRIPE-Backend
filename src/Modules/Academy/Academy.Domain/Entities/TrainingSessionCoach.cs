using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Academy.Domain.Entities;

/// <summary>Occurrence assignment to an existing HRMS staff member; the display name is a historical snapshot.</summary>
public sealed class TrainingSessionCoach : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public Guid SessionId { get; set; }
    public Guid StaffMemberId { get; set; }

    [AuditRedacted]
    public string FullName { get; set; } = string.Empty;
    public bool IsSubstitute { get; set; }
}
