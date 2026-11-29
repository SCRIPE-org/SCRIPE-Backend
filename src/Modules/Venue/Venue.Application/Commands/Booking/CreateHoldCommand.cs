using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Venue.Application.Commands;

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
/// <param name="ReservationId">Encrypted identifier of the draft or requested reservation.</param>
/// <param name="IdempotencyKey">Durable client idempotency key guarding hold creation.</param>
public sealed record CreateHoldCommand(string ReservationId, string IdempotencyKey = "")
    : ICommand<CreateHoldResult>,
        IRequireFeature,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets the resolved idempotency key for hold creation.</summary>
    public string IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKeyOrEmpty(IdempotencyKey);

    /// <summary>Gets a value indicating whether durable module receipt persistence handles idempotency.</summary>
    public bool UsesModuleReceiptStore => true;

    /// <summary>Gets the feature flag required to execute this command.</summary>
    public string RequiredFeatureName => "Venue.Enabled";

    /// <summary>Gets cache key prefixes invalidated upon successful hold creation.</summary>
    public string[] CachePrefixesToInvalidate => ["Reservations:", "BookingHolds:"];
}
