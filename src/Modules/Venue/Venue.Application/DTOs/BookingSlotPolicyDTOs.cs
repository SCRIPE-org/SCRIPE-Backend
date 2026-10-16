namespace Venue.Application.DTOs;

/// <summary>Input DTO for defining or updating a resource's booking slot policy.</summary>
/// <summary>
/// Represents the BookingSlotPolicyInput type.
/// </summary>
public sealed record BookingSlotPolicyInput(
    int SlotDurationMinutes,
    int StartIncrementMinutes,
    string? TimeZoneId = null,
    bool AllowMultiSlot = false
);

/// <summary>Response DTO representing a resource's booking slot policy.</summary>
/// <summary>
/// Represents the BookingSlotPolicyResponse type.
/// </summary>
public sealed record BookingSlotPolicyResponse(
    int SlotDurationMinutes,
    int StartIncrementMinutes,
    string? TimeZoneId,
    bool AllowMultiSlot
);
