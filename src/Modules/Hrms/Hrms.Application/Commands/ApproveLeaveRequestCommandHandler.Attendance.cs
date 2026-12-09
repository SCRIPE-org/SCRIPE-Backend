using Core.Application.Common;
using Hrms.Domain.Entities;
using Hrms.Domain.Enums;

namespace Hrms.Application.Commands;

public sealed partial class ApproveLeaveRequestCommandHandler
{
    private async Task<Error?> ReconcileApprovedAttendanceAsync(
        LeaveRequest leaveRequest,
        StaffMember staff,
        LeaveType leaveType,
        CancellationToken ct
    )
    {
        var existingAttendance = await _attendanceRepository!.GetByDateRangeAsync(
            leaveRequest.StartDate,
            leaveRequest.EndDate,
            staff.HomeBranchId,
            leaveRequest.StaffMemberId,
            ct
        );

        var confirmedAbsence = existingAttendance.FirstOrDefault(a => a.IsConfirmedAbsence);
        if (confirmedAbsence != null)
        {
            return Error.Conflict(
                "ConfirmedAbsenceConflict",
                $"Cannot approve leave request: a confirmed absence is recorded on {confirmedAbsence.Date:yyyy-MM-dd}. An authorized operator must reconcile the confirmed absence before leave approval."
            );
        }

        for (var d = leaveRequest.StartDate; d <= leaveRequest.EndDate; d = d.AddDays(1))
        {
            var record = existingAttendance.FirstOrDefault(a => a.Date == d);
            if (record != null)
            {
                record.LeaveRequestId = leaveRequest.Id;
                record.IsConfirmedAbsence = false;
                record.ConfirmedAbsenceReason = null;
                record.ConfirmedAbsenceByUserId = null;
                record.ConfirmedAbsenceAt = null;

                if (record.CheckInTime.HasValue || record.CheckOutTime.HasValue)
                {
                    record.Notes = string.IsNullOrWhiteSpace(record.Notes)
                        ? $"Approved Leave ({leaveType.Code}). Raw punches preserved."
                        : $"{record.Notes}; Approved Leave ({leaveType.Code}). Raw punches preserved.";
                    _attendanceRepository.Update(record);
                }
                else
                {
                    record.Status = AttendanceStatus.OnLeave;
                    record.Notes = $"Approved Leave ({leaveType.Code} - {leaveType.NameEn})";
                    _attendanceRepository.Update(record);
                }
            }
            else
            {
                var newRecord = new AttendanceRecord
                {
                    Id = Guid.NewGuid(),
                    TenantId = leaveRequest.TenantId,
                    StaffMemberId = leaveRequest.StaffMemberId,
                    Date = d,
                    Status = AttendanceStatus.OnLeave,
                    LeaveRequestId = leaveRequest.Id,
                    Source = AttendanceSource.Manual,
                    Timezone = "UTC",
                    Notes = $"Approved Leave ({leaveType.Code} - {leaveType.NameEn})",
                    IsConfirmedAbsence = false,
                };
                await _attendanceRepository.AddAsync(newRecord, ct);
            }
        }

        return null;
    }
}
