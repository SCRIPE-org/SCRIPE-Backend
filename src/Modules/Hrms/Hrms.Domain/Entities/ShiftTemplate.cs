using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Hrms.Domain.Entities;

/// <summary>
/// Reusable shift template for fixed or rotating work intervals.
/// Can represent normal day shifts or overnight shifts (e.g., 22:00 to 06:00 next day).
/// </summary>
public class ShiftTemplate : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string? Description { get; set; }

    /// <summary>
    /// Shift start time of day (e.g., 08:00:00 or 22:00:00).
    /// </summary>
    public TimeSpan StartTime { get; set; }

    /// <summary>
    /// Shift end time of day (e.g., 16:30:00 or 06:00:00).
    /// </summary>
    public TimeSpan EndTime { get; set; }

    /// <summary>
    /// Whether the shift crosses midnight (EndTime &lt; StartTime). Inferred or validated.
    /// </summary>
    public bool IsOvernight { get; set; }

    /// <summary>
    /// Unpaid break duration in minutes (e.g., 30 or 60).
    /// </summary>
    public int BreakMinutes { get; set; }

    /// <summary>
    /// Net scheduled payable duration in hours.
    /// Computed as (Gross Duration - BreakMinutes) in hours. Never negative or zero for overnight shifts.
    /// </summary>
    public decimal DurationHours { get; set; }

    /// <summary>
    /// Grace period in minutes for late arrival before being flagged.
    /// </summary>
    public int GraceLateMinutes { get; set; } = 15;

    /// <summary>
    /// Grace period in minutes for early departure before being flagged.
    /// </summary>
    public int GraceEarlyDepartureMinutes { get; set; } = 15;

    public new bool IsActive { get; set; } = true;
}
