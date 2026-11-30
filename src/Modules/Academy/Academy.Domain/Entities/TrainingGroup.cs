using Academy.Domain.Enums;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;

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
    /// Comma-separated list of DayOfWeek integers (0=Sunday .. 6=Saturday) e.g. "1,3" for Mon,Wed.
    /// </summary>
    public string? ScheduleDaysOfWeek { get; set; }

    /// <summary>
    /// Local start time in HH:mm format e.g. "16:00".
    /// </summary>
    public string? ScheduleStartTime { get; set; }

    /// <summary>
    /// Local end time in HH:mm format e.g. "17:30".
    /// </summary>
    public string? ScheduleEndTime { get; set; }

    /// <summary>
    /// Branch time zone identifier e.g. "Asia/Riyadh".
    /// </summary>
    public string? ScheduleTimeZoneId { get; set; }

    /// <summary>
    /// Concurrency token for optimistic locking on group capacity and roster updates.
    /// </summary>
    public byte[]? RowVersion { get; set; }

    public ICollection<GroupMembership> Memberships { get; set; } = new List<GroupMembership>();
    public ICollection<TrainingGroupCoach> Coaches { get; set; } = new List<TrainingGroupCoach>();
}
