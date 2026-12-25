using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Hrms.Domain.Enums;

namespace Hrms.Domain.Entities;

/// <summary>
/// Attendance-based payable unit sheet entry for a daily-wage worker linked to a project/site.
/// </summary>
public class DailyWageAttendanceEntry : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public Guid StaffMemberId { get; set; }
    public Guid? ProjectId { get; set; }
    public Guid? ConstructionSiteId { get; set; }
    public DateOnly WorkDate { get; set; }
    public Guid? AttendanceRecordId { get; set; }
    public decimal PayableUnits { get; set; } = 1m;

    [AuditRedacted]
    public decimal DailyRate { get; set; }
    public decimal OvertimeUnits { get; set; }

    [AuditRedacted]
    public decimal OvertimeRate { get; set; }

    [AuditRedacted]
    public decimal TotalAmount { get; set; }
    public string Currency { get; set; } = "EGP";
    public DailyWageEntryStatus Status { get; set; } = DailyWageEntryStatus.Draft;
    public Guid? PayrollRunId { get; set; }
    public string? ApprovedBy { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public string? RejectionReason { get; set; }
    public string? SubcontractorName { get; set; }
    public string? MusterBatchRef { get; set; }

    public virtual StaffMember StaffMember { get; set; } = default!;
    public virtual HrmsProject? Project { get; set; }
    public virtual ConstructionSite? ConstructionSite { get; set; }
    public virtual AttendanceRecord? AttendanceRecord { get; set; }
    public virtual PayrollRun? PayrollRun { get; set; }
}
