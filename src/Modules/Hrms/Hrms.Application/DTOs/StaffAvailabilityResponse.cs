namespace Hrms.Application.DTOs;

/// <summary>
/// StaffAvailability detail response DTO
/// </summary>
public sealed record StaffAvailabilityResponse(
    string Id,
    string StaffMemberId,
    int DayOfWeek,
    string StartTime,
    string EndTime,
    bool IsAvailable,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);
