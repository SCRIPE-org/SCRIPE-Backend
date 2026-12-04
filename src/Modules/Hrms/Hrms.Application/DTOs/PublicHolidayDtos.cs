namespace Hrms.Application.DTOs;

public sealed record PublicHolidayResponse(
    string Id,
    string NameEn,
    string NameAr,
    DateOnly Date,
    int Year,
    string? BranchId,
    bool IsActive,
    DateTime CreatedAt
);

public sealed record CreatePublicHolidayRequest(
    string NameEn,
    string NameAr,
    DateOnly Date,
    string? BranchId = null
);

public sealed record UpdatePublicHolidayRequest(
    string NameEn,
    string NameAr,
    DateOnly Date,
    string? BranchId,
    bool IsActive
);
