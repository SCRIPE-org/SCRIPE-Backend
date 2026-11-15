using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Venue.Application.Commands;

/// <summary>
/// T06 — converts a held booking into a confirmed one. Two compare-and-swaps inside one RSB
/// transaction: the <c>BookingHold</c> moves <c>Active -> Converted</c> (the linearization point,
/// D-24, and what stops the expiry job from later releasing a live booking's capacity), then the
/// <c>Reservation</c> moves <c>Held -> Confirmed</c>. Writes a zero-delta <c>HoldConverted</c> ledger
/// entry and a <c>T06</c> status-history row.
///
/// Capacity does not move: the allocation committed at hold time simply stops being hold-backed.
/// The quota slot does move — <c>Reserved-- / Used++</c> — but only after the transaction commits,
/// because that call has no inverse (see the handler).
///
/// Idempotent on <paramref name="IdempotencyKey"/> (D-09): a duplicate key returns the original
/// result without reconfirming or double-counting the quota. Valid from <c>Held</c> only; the
/// lifecycle also permits <c>PendingApproval -> Confirmed</c>, but that is T05's approval command.
///
/// A server-calculated <paramref name="PriceQuoteId"/> is required. The handler captures
/// CatalogPricing's immutable snapshot and binds only its opaque id through a guarded RSB update;
/// RSB never reads CatalogPricing persistence and payment remains outside this transition.
/// </summary>
/// <param name="ReservationId">Encrypted identifier of the held reservation to confirm.</param>
/// <param name="IdempotencyKey">Durable client idempotency key guarding confirmation.</param>
/// <param name="PriceQuoteId">Encrypted server-calculated CatalogPricing quote identifier.</param>
public sealed record ConfirmReservationCommand(
    string ReservationId,
    string IdempotencyKey,
    string PriceQuoteId
) : ICommand<ConfirmReservationResult>, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>
    /// Initializes a new instance of <see cref="ConfirmReservationCommand"/> using ambient idempotency context.
    /// </summary>
    /// <param name="reservationId">Encrypted identifier of the held reservation to confirm.</param>
    /// <param name="priceQuoteId">Encrypted server-calculated CatalogPricing quote identifier.</param>
    public ConfirmReservationCommand(string reservationId, string priceQuoteId)
        : this(reservationId, string.Empty, priceQuoteId) { }

    /// <summary>Gets the resolved idempotency key for reservation confirmation.</summary>
    public string IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);

    /// <summary>Gets a value indicating whether durable module receipt persistence handles idempotency.</summary>
    public bool UsesModuleReceiptStore => true;

    /// <summary>Gets the feature flag required to execute this command.</summary>
    public string RequiredFeatureName => "Venue.Enabled";

    /// <summary>Gets cache key prefixes invalidated upon successful confirmation.</summary>
    public string[] CachePrefixesToInvalidate => ["Reservations:", "BookingHolds:"];
}
