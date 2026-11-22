using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Venue.Application.Commands;

/// <summary>
/// T09 — atomically transitions a Confirmed reservation to CheckedIn. The command is independently
/// idempotent from every other lifecycle action and retains the allocation while the reservation is
/// in progress.
/// </summary>
/// <param name="ReservationId">Encrypted identifier of the confirmed reservation to check in.</param>
/// <param name="IdempotencyKey">Durable client idempotency key guarding check-in.</param>
public sealed record CheckInReservationCommand(string ReservationId, string IdempotencyKey = "")
    : ICommand<ReservationLifecycleActionResult>,
        IRequireFeature,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets the resolved idempotency key for check-in execution.</summary>
    public string IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);

    /// <summary>Gets a value indicating whether durable module receipt persistence handles idempotency.</summary>
    public bool UsesModuleReceiptStore => true;

    /// <summary>Gets the feature flag required to execute this command.</summary>
    public string RequiredFeatureName => "Venue.Enabled";

    /// <summary>Gets cache key prefixes invalidated upon successful check-in.</summary>
    public string[] CachePrefixesToInvalidate => ["Reservations:"];
}
