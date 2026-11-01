using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Academy.Domain.Enums;

namespace Academy.Domain.Entities;

/// <summary>
/// Operational training cohort/group delivering training under a ProgramOffering.
/// Enforces cohort capacity, coaching roster, and schedule assignment.
/// </summary>
public sealed class TrainingGroup : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>
    /// Parent program offering that this group belongs to.
    /// </summary>
    public Guid OfferingId { get; set; }
    public ProgramOffering? Offering { get; set; }

    public string NameEn { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public string? Code { get; set; }

    public int MinCapacity { get; set; } = 1;
    public int MaxCapacity { get; set; }
    public int ActiveMemberCount { get; set; }

    public TrainingGroupStatus Status { get; set; } = TrainingGroupStatus.Draft;

    public string? ScheduleDescriptionEn { get; set; }
    public string? ScheduleDescriptionAr { get; set; }

    /// <summary>
    /// Concurrency token for optimistic locking on group capacity and roster updates.
    /// </summary>
    public byte[]? RowVersion { get; set; }

    public ICollection<GroupMembership> Memberships { get; set; } = new List<GroupMembership>();
    public ICollection<TrainingGroupCoach> Coaches { get; set; } = new List<TrainingGroupCoach>();
}
