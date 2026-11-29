using Hrms.Domain.Enums;

namespace Hrms.Application.DTOs;

public sealed record LeaveRequestResponse(
    string Id,
    string StaffMemberId,
    string EmployeeCode,
    string StaffFullName,
    string? DepartmentName,
    string? BranchName,
    string LeaveTypeId,
    string LeaveTypeCode,
    string LeaveTypeNameEn,
    string LeaveTypeNameAr,
    LeaveCategory Category,
    bool DeductsFromAnnualBalance,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal TotalDays,
    LeaveRequestStatus Status,
    string Reason,
    string? AttachmentMediaId,
    string? AttachmentFileName,
    string? DecisionByUserId,
    DateTime? DecisionAt,
    string? DecisionReason,
    string? CancellationReason,
    DateTime? CancelledAt,
    string? CancelledByUserId,
    DateTime CreatedAt
);

public sealed record LeaveRequestListResponse(
    string Id,
    string StaffMemberId,
    string EmployeeCode,
    string StaffFullName,
    string? DepartmentName,
    string? BranchName,
    string LeaveTypeId,
    string LeaveTypeCode,
    string LeaveTypeNameEn,
    string LeaveTypeNameAr,
    LeaveCategory Category,
    bool DeductsFromAnnualBalance,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal TotalDays,
    LeaveRequestStatus Status,
    bool HasAttachment,
    DateTime CreatedAt
);

public sealed record CreateLeaveRequestRequest(
    string StaffMemberId,
    string LeaveTypeId,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal? TotalDays,
    string Reason,
    string? AttachmentMediaId = null,
    string? AttachmentFileName = null
);

public sealed record ApproveLeaveRequestRequest(
    string? DecisionReason = null,
    decimal? ConfirmedTotalDays = null
);

public sealed record RejectLeaveRequestRequest(
    string Reason
);

public sealed record CancelLeaveRequestRequest(
    string Reason
);
