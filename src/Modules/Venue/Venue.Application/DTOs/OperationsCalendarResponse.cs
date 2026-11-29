using Venue.Domain.Entities;

namespace Venue.Application.DTOs;

/// <summary>Bounded day projection for the operator resource-by-time calendar.</summary>
public sealed record OperationsCalendarResponse(
    DateOnly DateLocal,
    string TimeZoneId,
    DateTime FromUtc,
    DateTime ToUtc,
    DateTime AsOfUtc,
    bool IsTruncated,
    IReadOnlyList<OperationsCalendarBlockResponse> Blocks,
    IReadOnlyList<OperationsCalendarResourceProjection>? Resources = null,
    IReadOnlyList<OperationsCalendarClosureResponse>? Closures = null
);
