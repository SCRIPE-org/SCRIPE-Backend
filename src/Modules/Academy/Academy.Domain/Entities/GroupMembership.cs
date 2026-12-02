using Academy.Domain.Enums;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Academy.Domain.Entities;

/// <summary>
/// Effective-dated membership linking an athlete's active enrollment to a specific TrainingGroup.
/// Preserves complete historical membership trajectory across group transfers.
/// </summary>
public sealed class GroupMembership : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public Guid GroupId { get; set; }
    public TrainingGroup? Group { get; set; }

    public Guid EnrollmentId { get; set; }
    public AcademyEnrollment? Enrollment { get; set; }

    public Guid AthleteId { get; set; }
    public AcademyAthlete? Athlete { get; set; }

    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }

    public GroupMembershipStatus Status { get; set; } = GroupMembershipStatus.Active;

    /// <summary>
    /// Reason recorded when an athlete is transferred or removed from this group.
    /// </summary>
    public string? TransferReason { get; set; }

    /// <summary>
    /// Concurrency token for optimistic locking on membership transitions.
    /// </summary>
    public byte[]? RowVersion { get; set; }
}
