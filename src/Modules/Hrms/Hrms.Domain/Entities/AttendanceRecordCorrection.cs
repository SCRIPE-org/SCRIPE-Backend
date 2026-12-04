using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Hrms.Domain.Entities;

/// <summary>
/// Audited correction log for an AttendanceRecord.
/// Captures previous and new timestamps, worked hours, reason, and actor information.
/// </summary>
public class AttendanceRecordCorrection : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public Guid AttendanceRecordId { get; set; }

    public DateTimeOffset? PreviousCheckInTime { get; set; }
    public DateTimeOffset? PreviousCheckOutTime { get; set; }
    public DateTimeOffset? NewCheckInTime { get; set; }
    public DateTimeOffset? NewCheckOutTime { get; set; }

    public decimal PreviousWorkedHours { get; set; }
    public decimal NewWorkedHours { get; set; }

    public string Reason { get; set; } = string.Empty;
    public Guid? CorrectedByUserId { get; set; }
    public string? CorrectedByUserName { get; set; }

    public virtual AttendanceRecord AttendanceRecord { get; set; } = default!;
}
