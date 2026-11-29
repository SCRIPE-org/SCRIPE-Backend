using Venue.Domain.Availability;

namespace Venue.Application.DTOs;

/// <summary>
/// Represents the AvailabilitySearchResponse type.
/// </summary>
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
    DateTime AsOfUtc
);
