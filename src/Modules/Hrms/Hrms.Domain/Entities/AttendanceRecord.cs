using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using Hrms.Domain.Enums;

namespace Hrms.Domain.Entities;

public class AttendanceRecord : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }
    public Guid StaffMemberId { get; set; }
    public DateOnly Date { get; set; }
    public DateTimeOffset? CheckInTime { get; set; }
    public DateTimeOffset? CheckOutTime { get; set; }
    public decimal TotalWorkedHours { get; set; }
    public AttendanceSource Source { get; set; } = AttendanceSource.Manual;
    public AttendanceStatus Status { get; set; } = AttendanceStatus.Incomplete;
    public Guid? WorkScheduleId { get; set; }
    public Guid? ShiftTemplateId { get; set; }
    public string Timezone { get; set; } = "UTC";
    public string? ExternalRowKey { get; set; }
    public bool IsManuallyCorrected { get; set; } = false;
    public string? Notes { get; set; }

    // Sprint 3 - Attendance Policy & Lateness Deviations
    public int LateMinutes { get; set; }
    public int EarlyDepartureMinutes { get; set; }
    public bool IsLateWithinGrace { get; set; }
    public bool IsLateExceedingGrace { get; set; }
    public bool IsEarlyDepartureWithinGrace { get; set; }
    public bool IsEarlyDepartureExceedingGrace { get; set; }

    // Sprint 3 - Overtime Tracking & Authorization
    public int RecordedOvertimeMinutes { get; set; }
    public int ApprovedOvertimeMinutes { get; set; }
    public bool IsOvertimeApproved { get; set; }
    public Guid? OvertimeApprovedByUserId { get; set; }
    public DateTimeOffset? OvertimeApprovedAt { get; set; }
    public string? OvertimeApprovalNotes { get; set; }
    public EgyptianOvertimeCategory OvertimeCategory { get; set; } = EgyptianOvertimeCategory.None;
    public decimal? OvertimeMultiplier { get; set; }

    // Sprint 3 - Confirmed Absence (Explicit Action)
    public bool IsConfirmedAbsence { get; set; }
    public string? ConfirmedAbsenceReason { get; set; }
    public Guid? ConfirmedAbsenceByUserId { get; set; }
    public DateTimeOffset? ConfirmedAbsenceAt { get; set; }

    // Phase 04 Sprint 03 - Leave Request Link
    public Guid? LeaveRequestId { get; set; }

    // Contracting Operations - Project/Site & GPS Attendance
    public Guid? ProjectId { get; set; }
    public Guid? ConstructionSiteId { get; set; }
    public decimal? CheckInLatitude { get; set; }
    public decimal? CheckInLongitude { get; set; }
    public decimal? CheckInAccuracyMeters { get; set; }
    public decimal? CheckInDistanceMeters { get; set; }
    public GeofenceValidationStatus CheckInGeofenceStatus { get; set; } =
        GeofenceValidationStatus.NotApplicable;
    public decimal? CheckOutLatitude { get; set; }
    public decimal? CheckOutLongitude { get; set; }
    public decimal? CheckOutAccuracyMeters { get; set; }
    public decimal? CheckOutDistanceMeters { get; set; }
    public GeofenceValidationStatus CheckOutGeofenceStatus { get; set; } =
        GeofenceValidationStatus.NotApplicable;
    public string? GeofenceOverrideReason { get; set; }
    public string? DeviceInfo { get; set; }

    public virtual StaffMember StaffMember { get; set; } = default!;
    public virtual WorkSchedule? WorkSchedule { get; set; }
    public virtual ShiftTemplate? ShiftTemplate { get; set; }
    public virtual LeaveRequest? LeaveRequest { get; set; }
    public virtual HrmsProject? Project { get; set; }
    public virtual ConstructionSite? ConstructionSite { get; set; }
    public virtual ICollection<AttendanceRecordCorrection> Corrections { get; set; } =
        new List<AttendanceRecordCorrection>();
}
