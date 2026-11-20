using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Venue.Application.Commands;

/// <summary>
/// T13 ordinary pre-arrival cancellation. CheckedIn cancellation remains separately
/// authorized T17 and is intentionally not represented by this command.
/// </summary>
/// <param name="ReservationId">Encrypted identifier of the reservation to cancel.</param>
/// <param name="IdempotencyKey">Durable client idempotency key guarding cancellation.</param>
/// <param name="Reason">Mandatory cancellation reason persisted in status history.</param>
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
    /// <summary>
    /// Initializes a new instance of <see cref="CancelReservationCommand"/> using ambient idempotency context.
    /// </summary>
    /// <param name="reservationId">Encrypted identifier of the reservation to cancel.</param>
    /// <param name="reason">Mandatory cancellation reason persisted in status history.</param>
    public CancelReservationCommand(string reservationId, string reason)
        : this(reservationId, string.Empty, reason) { }

    /// <summary>Gets the resolved idempotency key for reservation cancellation.</summary>
    public string IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);

    /// <summary>Gets a value indicating whether durable module receipt persistence handles idempotency.</summary>
    public bool UsesModuleReceiptStore => true;

    /// <summary>Gets the feature flag required to execute this command.</summary>
    public string RequiredFeatureName => "Venue.Enabled";

    /// <summary>Gets cache key prefixes invalidated upon successful cancellation.</summary>
    public string[] CachePrefixesToInvalidate => ["Reservations:", "BookingHolds:"];
}
