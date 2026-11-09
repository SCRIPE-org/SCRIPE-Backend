using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Venue.Application.Commands;

/// <summary>
/// T01 — creates the single <see cref="Venue.Domain.Entities.Reservation"/>
/// row for a booking's entire lifecycle, in <see cref="Venue.Domain.Entities.ReservationStatus.Draft"/>
/// (Decision Register D-01, 2026-08-07 changelog entry). <paramref name="BookerPartyId"/>/
/// <paramref name="PayerPartyId"/> default to <paramref name="CustomerPartyId"/> when omitted —
/// the common case where the customer books and pays for themself; pass them explicitly when the
/// booker or payer is a distinct Party (Release 1 mandatory scenario: guardian and payer as
/// different parties). When supplied, <paramref name="IdempotencyKey"/> binds this draft intent
/// to one durable Venue receipt; reusing it with different draft data returns a conflict.
/// </summary>
public sealed record CreateBookingDraftCommand(
    string ResourceId,
    string CustomerPartyId,
    string? BookerPartyId,
    string? PayerPartyId,
    DateTime RequestedStartUtc,
    DateTime RequestedEndUtc,
    int Quantity,
    string? IdempotencyKey = null
) : ICommand<string>, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["Reservations:"];
}

/// <summary>
/// T02 — transitions a <see cref="Venue.Domain.Entities.Reservation"/> from
/// <c>Draft</c> to <c>Requested</c> and writes the <see cref="Venue.Domain.Entities.BookingRequest"/>
/// satellite row marking the formal request.
/// </summary>
public sealed record RequestBookingCommand(string ReservationId)
    : ICommand<string>,
        IRequireFeature,
        IInvalidatesCache,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["Reservations:", "BookingRequests:"];
}

/// <summary>Result of a successful <see cref="CreateHoldCommand"/>.</summary>
/// <summary>
/// Represents the CreateHoldResult type.
/// </summary>
public sealed record CreateHoldResult(
    string ReservationId,
    string BookingHoldId,
    DateTime ExpiresAtUtc
);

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
public sealed record CreateHoldCommand(string ReservationId, string IdempotencyKey = "")
    : ICommand<CreateHoldResult>,
        IRequireFeature,
        IInvalidatesCache,
        IIdempotentCommand
{
    public string IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["Reservations:", "BookingHolds:"];
}

/// <summary>Result of a successful <see cref="ConfirmReservationCommand"/>.</summary>
/// <summary>
/// Represents the ConfirmReservationResult type.
/// </summary>
public sealed record ConfirmReservationResult(string ReservationId, string BookingHoldId);

/// <summary>
/// T06 — converts a held booking into a confirmed one. Two compare-and-swaps inside one RSB
/// transaction: the <c>BookingHold</c> moves <c>Active → Converted</c> (the linearization point,
/// D-24, and what stops the expiry job from later releasing a live booking's capacity), then the
/// <c>Reservation</c> moves <c>Held → Confirmed</c>. Writes a zero-delta <c>HoldConverted</c> ledger
/// entry and a <c>T06</c> status-history row.
///
/// Capacity does not move: the allocation committed at hold time simply stops being hold-backed.
/// The quota slot does move — <c>Reserved── / Used++</c> — but only after the transaction commits,
/// because that call has no inverse (see the handler).
///
/// Idempotent on <paramref name="IdempotencyKey"/> (D-09): a duplicate key returns the original
/// result without reconfirming or double-counting the quota. Valid from <c>Held</c> only; the
/// lifecycle also permits <c>PendingApproval → Confirmed</c>, but that is T05's approval command.
///
/// A server-calculated <paramref name="PriceQuoteId"/> is required. The handler captures
/// CatalogPricing's immutable snapshot and binds only its opaque id through a guarded RSB update;
/// RSB never reads CatalogPricing persistence and payment remains outside this transition.
/// </summary>
public sealed record ConfirmReservationCommand(
    string ReservationId,
    string IdempotencyKey,
    string PriceQuoteId
) : ICommand<ConfirmReservationResult>, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    public ConfirmReservationCommand(string reservationId, string priceQuoteId)
        : this(reservationId, string.Empty, priceQuoteId) { }

    public string IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["Reservations:", "BookingHolds:"];
}

/// <summary>
/// Result shared by the narrow live-operation lifecycle actions. Both fields are deliberately
/// transport-safe: the reservation id remains encrypted and <paramref name="Status"/> is the
/// canonical <see cref="Venue.Domain.Entities.ReservationStatus"/> name.
/// </summary>
public sealed record ReservationLifecycleActionResult(string ReservationId, string Status);

/// <summary>
/// T09 — atomically transitions a Confirmed reservation to CheckedIn. The command is independently
/// idempotent from every other lifecycle action and retains the allocation while the reservation is
/// in progress.
/// </summary>
public sealed record CheckInReservationCommand(string ReservationId, string IdempotencyKey = "")
    : ICommand<ReservationLifecycleActionResult>,
        IRequireFeature,
        IInvalidatesCache,
        IIdempotentCommand
{
    public string IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["Reservations:"];
}

/// <summary>
/// T10 — atomically transitions a CheckedIn reservation to Completed and returns its capacity.
/// </summary>
public sealed record CompleteReservationCommand(string ReservationId, string IdempotencyKey = "")
    : ICommand<ReservationLifecycleActionResult>,
        IRequireFeature,
        IInvalidatesCache,
        IIdempotentCommand
{
    public string IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["Reservations:"];
}

/// <summary>
/// T12 — atomically transitions a Confirmed reservation to NoShow and returns its capacity. A
/// bounded, non-blank operator reason is mandatory and is persisted on the T12 status-history row.
/// </summary>
public sealed record MarkReservationNoShowCommand(
    string ReservationId,
    string IdempotencyKey,
    string Reason
)
    : ICommand<ReservationLifecycleActionResult>,
        IRequireFeature,
        IInvalidatesCache,
        IIdempotentCommand
{
    public MarkReservationNoShowCommand(string reservationId, string reason)
        : this(reservationId, string.Empty, reason) { }

    public string IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["Reservations:"];
}

/// <summary>T13 ordinary pre-arrival cancellation. CheckedIn cancellation remains separately
/// authorized T17 and is intentionally not represented by this command.</summary>
/// <summary>
/// Represents the CancelReservationCommand type.
/// </summary>
public sealed record CancelReservationCommand(
    string ReservationId,
    string IdempotencyKey,
    string Reason
)
    : ICommand<ReservationLifecycleActionResult>,
        IRequireFeature,
        IInvalidatesCache,
        IIdempotentCommand
{
    public CancelReservationCommand(string reservationId, string reason)
        : this(reservationId, string.Empty, reason) { }

    public string IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["Reservations:", "BookingHolds:"];
}

/// <summary>T14 Confirmed -> Confirmed interval mutation after an atomic capacity transfer.</summary>
/// <summary>
/// Represents the RescheduleReservationCommand type.
/// </summary>
public sealed record RescheduleReservationCommand(
    string ReservationId,
    string ResourceId,
    DateTime RequestedStartUtc,
    DateTime RequestedEndUtc,
    string IdempotencyKey,
    string? PriceQuoteId = null
)
    : ICommand<ReservationLifecycleActionResult>,
        IRequireFeature,
        IInvalidatesCache,
        IIdempotentCommand
{
    public RescheduleReservationCommand(
        string reservationId,
        string resourceId,
        DateTime requestedStartUtc,
        DateTime requestedEndUtc,
        string? priceQuoteId = null
    )
        : this(
            reservationId,
            resourceId,
            requestedStartUtc,
            requestedEndUtc,
            string.Empty,
            priceQuoteId
        ) { }

    public string IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["Reservations:"];
}

/// <summary>T15 Confirmed -> Confirmed resource mutation after an atomic capacity transfer.</summary>
/// <summary>
/// Represents the ChangeReservationResourceCommand type.
/// </summary>
public sealed record ChangeReservationResourceCommand(
    string ReservationId,
    string TargetResourceId,
    DateTime RequestedStartUtc,
    DateTime RequestedEndUtc,
    string IdempotencyKey,
    string? PriceQuoteId = null
)
    : ICommand<ReservationLifecycleActionResult>,
        IRequireFeature,
        IInvalidatesCache,
        IIdempotentCommand
{
    public byte[]? RowVersion { get; set; }

    public ChangeReservationResourceCommand(
        string reservationId,
        string targetResourceId,
        DateTime requestedStartUtc,
        DateTime requestedEndUtc,
        string? priceQuoteId = null
    )
        : this(
            reservationId,
            targetResourceId,
            requestedStartUtc,
            requestedEndUtc,
            string.Empty,
            priceQuoteId
        ) { }

    public string IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);
    public string RequiredFeatureName => "Venue.Enabled";
    public string[] CachePrefixesToInvalidate => ["Reservations:"];
}
