using Venue.Domain.Entities;

namespace Venue.Application.DTOs;

/// <summary>
/// One append-only lifecycle event. Actor identity is omitted until an approved identity reader exists.
/// </summary>
/// <param name="FromStatus">Previous reservation status, if applicable.</param>
/// <param name="ToStatus">Target reservation status recorded by the transition.</param>
/// <param name="TransitionCode">Machine-readable transition code.</param>
/// <param name="OccurredAtUtc">UTC timestamp when the transition occurred.</param>
/// <param name="Reason">Optional operator or guest reason associated with the transition.</param>
public sealed record ReservationStatusHistoryResponse(
    ReservationStatus? FromStatus,
    ReservationStatus ToStatus,
    string TransitionCode,
    DateTime OccurredAtUtc,
    string? Reason
);
