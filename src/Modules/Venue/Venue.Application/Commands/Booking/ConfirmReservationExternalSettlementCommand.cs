using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Venue.Application.DTOs;

namespace Venue.Application.Commands;

/// <summary>
/// Explicitly confirms external settlement for an <see cref="Core.Domain.Enums.CommercialSettlementMode.ExternalSettlement"/>
/// reservation, storing the external reference, UTC audit metadata, and outbox event idempotently.
/// </summary>
public sealed record ConfirmReservationExternalSettlementCommand(
    string ReservationId,
    string ExternalSettlementReference,
    string? Notes = null,
    string? IdempotencyKey = null
) : ICommand<ReservationResponse>, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets the resolved idempotency key guarding external settlement confirmation.</summary>
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);

    /// <summary>Gets a value indicating whether durable module receipt persistence handles idempotency.</summary>
    public bool UsesModuleReceiptStore => true;

    /// <summary>Gets the feature flag required to execute this command.</summary>
    public string RequiredFeatureName => "Venue.Enabled";

    /// <summary>Gets cache key prefixes invalidated upon confirmation.</summary>
    public string[] CachePrefixesToInvalidate => ["Reservations:"];
}
