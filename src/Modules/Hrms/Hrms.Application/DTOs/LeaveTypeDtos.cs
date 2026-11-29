using Hrms.Domain.Enums;

namespace Hrms.Application.DTOs;

public sealed record LeaveTypeResponse(
    string Id,
    string NameEn,
    string NameAr,
    string Code,
    LeaveCategory Category,
    bool DeductsFromAnnualBalance,
    int? MaxConsecutiveDays,
    int? MaxDaysPerYear,
    bool RequiresAttachment,
    bool IsPaid,
    bool IsActive,
    string? Description,
    DateTime CreatedAt
);

public sealed record LeaveTypeListResponse(
    string Id,
    string NameEn,
    string NameAr,
    string Code,
    LeaveCategory Category,
    bool DeductsFromAnnualBalance,
    bool RequiresAttachment,
    bool IsPaid,
    bool IsActive
);

public sealed record CreateLeaveTypeRequest(
    string NameEn,
    string NameAr,
    string Code,
    LeaveCategory Category,
    bool DeductsFromAnnualBalance = true,
    int? MaxConsecutiveDays = null,
    int? MaxDaysPerYear = null,
    bool RequiresAttachment = false,
    bool IsPaid = true,
    string? Description = null
);

public sealed record UpdateLeaveTypeRequest(
    string NameEn,
    string NameAr,
    string Code,
    LeaveCategory Category,
    bool DeductsFromAnnualBalance,
    int? MaxConsecutiveDays,
    int? MaxDaysPerYear,
    bool RequiresAttachment,
    bool IsPaid,
    bool IsActive,
    string? Description
);
