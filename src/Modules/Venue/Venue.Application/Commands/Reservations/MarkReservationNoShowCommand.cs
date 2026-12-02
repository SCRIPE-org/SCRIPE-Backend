using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Venue.Application.Commands;

/// <summary>
/// T12 — atomically transitions a Confirmed reservation to NoShow and returns its capacity. A
/// bounded, non-blank operator reason is mandatory and is persisted on the T12 status-history row.
/// </summary>
/// <param name="ReservationId">Encrypted identifier of the confirmed reservation.</param>
/// <param name="IdempotencyKey">Durable client idempotency key guarding the transition.</param>
/// <param name="Reason">Mandatory operator reason persisted in status history.</param>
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
    /// <summary>
    /// Initializes a new instance of <see cref="MarkReservationNoShowCommand"/> using ambient idempotency context.
    /// </summary>
    /// <param name="reservationId">Encrypted identifier of the confirmed reservation.</param>
    /// <param name="reason">Mandatory operator reason persisted in status history.</param>
    public MarkReservationNoShowCommand(string reservationId, string reason)
        : this(reservationId, string.Empty, reason) { }

    /// <summary>Gets the resolved idempotency key for marking no-show.</summary>
    public string IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);

    /// <summary>Gets a value indicating whether durable module receipt persistence handles idempotency.</summary>
    public bool UsesModuleReceiptStore => true;

    /// <summary>Gets the feature flag required to execute this command.</summary>
    public string RequiredFeatureName => "Venue.Enabled";

    /// <summary>Gets cache key prefixes invalidated upon successful no-show transition.</summary>
    public string[] CachePrefixesToInvalidate => ["Reservations:"];
}
