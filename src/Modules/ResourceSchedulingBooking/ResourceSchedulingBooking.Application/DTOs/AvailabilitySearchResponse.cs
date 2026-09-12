using ResourceSchedulingBooking.Domain.Availability;

namespace ResourceSchedulingBooking.Application.DTOs;

public sealed record AvailabilitySearchResponse(
    string ResourceId,
    string ResourceName,
    string TimeZoneId,
    DateTime StartUtc,
    DateTime EndUtc,
    int RequestedQuantity,
    bool IsAvailable,
    AvailabilitySourceLayer DecidingLayer,
    string ReasonCode,
    string? Reason,
    int MaximumCapacity,
    int ConsumedCapacity,
    int RemainingCapacity,
    DateTime AsOfUtc);
