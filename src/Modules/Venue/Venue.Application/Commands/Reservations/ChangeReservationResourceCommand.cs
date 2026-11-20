using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Venue.Application.Commands;

/// <summary>
/// T15 Confirmed -&gt; Confirmed resource mutation after an atomic capacity transfer.
/// </summary>
/// <param name="ReservationId">Encrypted identifier of the confirmed reservation.</param>
/// <param name="TargetResourceId">Encrypted identifier of the target resource.</param>
/// <param name="RequestedStartUtc">Target reservation start timestamp in UTC.</param>
/// <param name="RequestedEndUtc">Target reservation end timestamp in UTC.</param>
/// <param name="IdempotencyKey">Durable client idempotency key guarding resource change.</param>
/// <param name="PriceQuoteId">Optional updated CatalogPricing quote identifier.</param>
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
    /// <summary>
    /// Gets or sets the optional optimistic concurrency token expected on the reservation row.
    /// </summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>
    /// Initializes a new instance of <see cref="ChangeReservationResourceCommand"/> using ambient idempotency context.
    /// </summary>
    /// <param name="reservationId">Encrypted identifier of the confirmed reservation.</param>
    /// <param name="targetResourceId">Encrypted identifier of the target resource.</param>
    /// <param name="requestedStartUtc">Target reservation start timestamp in UTC.</param>
    /// <param name="requestedEndUtc">Target reservation end timestamp in UTC.</param>
    /// <param name="priceQuoteId">Optional updated CatalogPricing quote identifier.</param>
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

    /// <summary>Gets the resolved idempotency key for changing the reservation resource.</summary>
    public string IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);

    /// <summary>Gets a value indicating whether durable module receipt persistence handles idempotency.</summary>
    public bool UsesModuleReceiptStore => true;

    /// <summary>Gets the feature flag required to execute this command.</summary>
    public string RequiredFeatureName => "Venue.Enabled";

    /// <summary>Gets cache key prefixes invalidated upon successful resource change.</summary>
    public string[] CachePrefixesToInvalidate => ["Reservations:"];
}
