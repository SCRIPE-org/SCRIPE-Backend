using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Hrms.Domain.Entities;

/// <summary>
/// Tenant-scoped weekly work schedule defining working days, rest days, expected hours,
/// and attendance policy grace periods.
/// </summary>
public class WorkSchedule : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string? Description { get; set; }
    public new bool IsActive { get; set; } = true;

    /// <summary>
    /// Total expected payable/working weekly hours (e.g. 40.00, 48.00).
    /// </summary>
    public decimal WeeklyHours { get; set; }

    /// <summary>
    /// Grace period in minutes for late arrival before being marked as late (policy placement).
    /// </summary>
    public int GraceLateMinutes { get; set; } = 15;

    /// <summary>
    /// Grace period in minutes for early departure before being flagged (policy placement).
    /// </summary>
    public int GraceEarlyDepartureMinutes { get; set; } = 15;

    /// <summary>
    /// The days comprising the weekly schedule pattern.
    /// </summary>
    public virtual ICollection<WorkScheduleDay> Days { get; set; } = new List<WorkScheduleDay>();
}
