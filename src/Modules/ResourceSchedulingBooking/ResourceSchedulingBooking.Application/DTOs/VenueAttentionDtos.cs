namespace ResourceSchedulingBooking.Application.DTOs;

/// <summary>Read-only operator projection; source mutations stay with their existing workflows.</summary>
public sealed record VenueAttentionSignalResponse(
    string Kind,
    string Severity,
    string ResourceId,
    string ResourceName,
    string? ReservationId,
    string? BlockId,
    DateTime? StartUtc,
    DateTime? EndUtc,
    DateTime OccurredAtUtc);

public sealed record VenueAttentionPageResponse(
    IReadOnlyList<VenueAttentionSignalResponse> Items,
    int TotalCount,
    int Page,
    int PageSize,
    DateTime AsOfUtc);
