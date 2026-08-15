using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;

namespace ResourceSchedulingBooking.Application.Commands;

/// <summary>
/// T01 — creates the single <see cref="ResourceSchedulingBooking.Domain.Entities.Reservation"/>
/// row for a booking's entire lifecycle, in <see cref="ResourceSchedulingBooking.Domain.Entities.ReservationStatus.Draft"/>
/// (Decision Register D-01, 2026-08-07 changelog entry). <paramref name="BookerPartyId"/>/
/// <paramref name="PayerPartyId"/> default to <paramref name="CustomerPartyId"/> when omitted —
/// the common case where the customer books and pays for themself; pass them explicitly when the
/// booker or payer is a distinct Party (Release 1 mandatory scenario: guardian and payer as
/// different parties).
/// </summary>
public sealed record CreateBookingDraftCommand(
    string ResourceId,
    string CustomerPartyId,
    string? BookerPartyId,
    string? PayerPartyId,
    DateTime RequestedStartUtc,
    DateTime RequestedEndUtc,
    int Quantity
) : ICommand<string>, IRequireFeature, IInvalidatesCache
{
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["Reservations:"];
}

/// <summary>
/// T02 — transitions a <see cref="ResourceSchedulingBooking.Domain.Entities.Reservation"/> from
/// <c>Draft</c> to <c>Requested</c> and writes the <see cref="ResourceSchedulingBooking.Domain.Entities.BookingRequest"/>
/// satellite row marking the formal request.
/// </summary>
public sealed record RequestBookingCommand(
    string ReservationId
) : ICommand<string>, IRequireFeature, IInvalidatesCache
{
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["Reservations:", "BookingRequests:"];
}

/// <summary>Result of a successful <see cref="CreateHoldCommand"/>.</summary>
public sealed record CreateHoldResult(string ReservationId, string BookingHoldId, DateTime ExpiresAtUtc);

/// <summary>
/// T03/T04 — the centerpiece booking command. Atomically (D-24 CAS retry + single DB transaction):
/// re-resolves authorization (D-21), resolves availability, evaluates conflict via the sibling
/// work package's pure <c>ConflictEvaluator</c>, commits the versioned capacity bucket update,
/// reserves one <c>Venue.MaxReservationsPerMonth</c> quota slot (D-22, both-or-neither with
/// capacity), and writes <c>BookingHold</c> + <c>CapacityLedgerEntry</c> + <c>BookingStatusHistory</c>.
/// Idempotent on <paramref name="IdempotencyKey"/> (D-09): a duplicate key returns the original
/// result without re-executing or double-reserving. Valid from <c>Draft</c> or <c>Requested</c>
/// (T04's walk-in fast path and T03's normal path are the same command/handler).
/// </summary>
public sealed record CreateHoldCommand(
    string ReservationId,
    string IdempotencyKey
) : ICommand<CreateHoldResult>, IRequireFeature, IInvalidatesCache
{
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["Reservations:", "BookingHolds:"];
}
