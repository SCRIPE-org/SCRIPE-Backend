using Venue.Domain.Entities;

namespace Venue.Application.DTOs;

/// <summary>Response shape for a resource profile's operating policy (null when not yet configured).</summary>
/// <summary>
/// Represents the OperatingPolicyResponse type.
/// </summary>
public sealed record OperatingPolicyResponse(
    string TimeZoneId,
    OperatingDays Days,
    TimeOnly OpensAt,
    TimeOnly ClosesAt,
    int SetupBufferMinutes,
    int CleanupBufferMinutes
);
