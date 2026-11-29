using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Venue.Application.Commands;

/// <summary>
/// T14 Confirmed -&gt; Confirmed interval mutation after an atomic capacity transfer.
/// </summary>
/// <param name="ReservationId">Encrypted identifier of the confirmed reservation to reschedule.</param>
/// <param name="ResourceId">Encrypted resource identifier expected to match the reservation.</param>
/// <param name="RequestedStartUtc">New scheduled start timestamp in UTC.</param>
/// <param name="RequestedEndUtc">New scheduled end timestamp in UTC.</param>
/// <param name="IdempotencyKey">Durable client idempotency key guarding rescheduling.</param>
/// <param name="PriceQuoteId">Optional updated CatalogPricing quote identifier.</param>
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
    /// <summary>
    /// Gets or sets the optional optimistic concurrency token expected on the reservation row.
    /// </summary>
    public byte[]? RowVersion { get; set; }

    /// <summary>
    /// Initializes a new instance of <see cref="RescheduleReservationCommand"/> using ambient idempotency context.
    /// </summary>
    /// <param name="reservationId">Encrypted identifier of the confirmed reservation to reschedule.</param>
    /// <param name="resourceId">Encrypted resource identifier expected to match the reservation.</param>
    /// <param name="requestedStartUtc">New scheduled start timestamp in UTC.</param>
    /// <param name="requestedEndUtc">New scheduled end timestamp in UTC.</param>
    /// <param name="priceQuoteId">Optional updated CatalogPricing quote identifier.</param>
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

    /// <summary>Gets the resolved idempotency key for rescheduling.</summary>
    public string IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);

    /// <summary>Gets a value indicating whether durable module receipt persistence handles idempotency.</summary>
    public bool UsesModuleReceiptStore => true;

    /// <summary>Gets the feature flag required to execute this command.</summary>
    public string RequiredFeatureName => "Venue.Enabled";

    /// <summary>Gets cache key prefixes invalidated upon successful rescheduling.</summary>
    public string[] CachePrefixesToInvalidate => ["Reservations:"];
}
