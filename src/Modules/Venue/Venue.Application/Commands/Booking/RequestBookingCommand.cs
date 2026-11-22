using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Venue.Application.Commands;

/// <summary>
/// T02 — transitions a <see cref="Venue.Domain.Entities.Reservation"/> from
/// <c>Draft</c> to <c>Requested</c> and writes the <see cref="Venue.Domain.Entities.BookingRequest"/>
/// satellite row marking the formal request.
/// </summary>
/// <param name="ReservationId">Encrypted identifier of the draft reservation to request.</param>
public sealed record RequestBookingCommand(string ReservationId)
    : ICommand<string>,
        IRequireFeature,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets the resolved idempotency key from the ambient HTTP context, if present.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets a value indicating whether this command uses a module-owned receipt table (uses shared L1 cache).</summary>
    public bool UsesModuleReceiptStore => false;

    /// <summary>Gets the feature flag required to execute this command.</summary>
    public string RequiredFeatureName => "Venue.Enabled";

    /// <summary>Gets cache key prefixes invalidated upon successful booking request submission.</summary>
    public string[] CachePrefixesToInvalidate => ["Reservations:", "BookingRequests:"];
}
