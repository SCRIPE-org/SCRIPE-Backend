using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Hrms.Domain.Entities;

/// <summary>
/// Definition of expected working hours and breaks for a specific day of week within a WorkSchedule.
/// </summary>
public class WorkScheduleDay : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public Guid WorkScheduleId { get; set; }
    public virtual WorkSchedule? WorkSchedule { get; set; }

    /// <summary>
    /// 0 = Sunday, 1 = Monday, ..., 6 = Saturday.
    /// </summary>
    public DayOfWeek DayOfWeek { get; set; }

    public bool IsWorkingDay { get; set; }

    /// <summary>
    /// Daily scheduled start time (e.g., 08:30:00). Null for rest days.
    /// </summary>
    public TimeSpan? StartTime { get; set; }

    /// <summary>
    /// Daily scheduled end time (e.g., 17:00:00). Null for rest days.
    /// </summary>
    public TimeSpan? EndTime { get; set; }

    /// <summary>
    /// Unpaid or scheduled break duration in minutes (e.g., 60).
    /// </summary>
    public int BreakMinutes { get; set; }

    /// <summary>
    /// Net scheduled working hours for this day (e.g., 8.00). 0 for rest days.
    /// </summary>
    public decimal ExpectedHours { get; set; }
}
