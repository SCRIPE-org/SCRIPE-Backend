namespace Hrms.Application.DTOs;

/// <summary>
/// StaffAvailability list response DTO (used in paginated lists)
/// </summary>
public sealed record StaffAvailabilityListResponse(
    string Id,
    string StaffMemberId,
    int DayOfWeek,
    string StartTime,
    string EndTime,
    bool IsAvailable
);
