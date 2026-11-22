using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Venue.Application.Commands;

/// <summary>
/// T10 — atomically transitions a CheckedIn reservation to Completed and returns its capacity.
/// </summary>
/// <param name="ReservationId">Encrypted identifier of the checked-in reservation to complete.</param>
/// <param name="IdempotencyKey">Durable client idempotency key guarding completion.</param>
public sealed record CompleteReservationCommand(string ReservationId, string IdempotencyKey = "")
    : ICommand<ReservationLifecycleActionResult>,
        IRequireFeature,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets the resolved idempotency key for completion execution.</summary>
    public string IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);

    /// <summary>Gets a value indicating whether durable module receipt persistence handles idempotency.</summary>
    public bool UsesModuleReceiptStore => true;

    /// <summary>Gets the feature flag required to execute this command.</summary>
    public string RequiredFeatureName => "Venue.Enabled";

    /// <summary>Gets cache key prefixes invalidated upon successful completion.</summary>
    public string[] CachePrefixesToInvalidate => ["Reservations:"];
}
