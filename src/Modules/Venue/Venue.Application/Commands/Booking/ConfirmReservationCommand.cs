using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Core.Domain.Enums;

namespace Venue.Application.Commands;

/// <summary>
/// T06 — converts a held booking into a confirmed one. Two compare-and-swaps inside one RSB
/// transaction: the <c>BookingHold</c> moves <c>Active -&gt; Converted</c> (the linearization point,
/// D-24, and what stops the expiry job from later releasing a live booking's capacity), then the
/// <c>Reservation</c> moves <c>Held -&gt; Confirmed</c>. Writes a zero-delta <c>HoldConverted</c> ledger
/// entry and a <c>T06</c> status-history row.
///
/// Capacity does not move: the allocation committed at hold time simply stops being hold-backed.
/// The quota slot does move — <c>Reserved-- / Used++</c> — but only after the transaction commits,
/// because that call has no inverse (see the handler).
///
/// Idempotent on <paramref name="IdempotencyKey"/> (D-09): a duplicate key returns the original
/// result without reconfirming or double-counting the quota. Valid from <c>Held</c> only; the
/// lifecycle also permits <c>PendingApproval -&gt; Confirmed</c>, but that is T05's approval command.
///
/// When <c>CatalogPricing</c> is enabled and available, a server-calculated <paramref name="PriceQuoteId"/>
/// captures and binds an immutable snapshot; when <c>CatalogPricing</c> or <c>Finance</c> is disabled/absent,
/// settlement resolves to <see cref="CommercialSettlementMode.FreeNonCommercial"/> or
/// <see cref="CommercialSettlementMode.ExternalSettlement"/> through capability negotiation.
/// </summary>
/// <param name="ReservationId">Encrypted identifier of the held reservation to confirm.</param>
/// <param name="IdempotencyKey">Durable client idempotency key guarding confirmation.</param>
/// <param name="PriceQuoteId">Encrypted server-calculated CatalogPricing quote identifier, or null when pricing is absent or non-commercial.</param>
/// <param name="SettlementMode">Optional requested commercial settlement mode.</param>
/// <param name="ExternalSettlementReference">Optional inline external settlement reference when settling externally.</param>
public sealed record ConfirmReservationCommand(
    string ReservationId,
    string IdempotencyKey,
    string? PriceQuoteId,
    CommercialSettlementMode? SettlementMode = null,
    string? ExternalSettlementReference = null
) : ICommand<ConfirmReservationResult>, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ConfirmReservationCommand"/> using ambient idempotency context.
    /// </summary>
    /// <param name="reservationId">Encrypted identifier of the held reservation to confirm.</param>
    /// <param name="priceQuoteId">Optional encrypted CatalogPricing quote identifier.</param>
    public ConfirmReservationCommand(string reservationId, string? priceQuoteId = null)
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
