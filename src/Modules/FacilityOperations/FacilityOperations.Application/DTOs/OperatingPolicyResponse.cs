using FacilityOperations.Domain.Entities;

namespace FacilityOperations.Application.DTOs;

/// <summary>Response shape for a resource profile's operating policy (null when not yet configured).</summary>
public sealed record OperatingPolicyResponse(
    string TimeZoneId,
    OperatingDays Days,
    TimeOnly OpensAt,
    TimeOnly ClosesAt,
    int SetupBufferMinutes,
    int CleanupBufferMinutes
);
