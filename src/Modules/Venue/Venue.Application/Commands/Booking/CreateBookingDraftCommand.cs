using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Venue.Application.Commands;

/// <summary>
/// T01 — creates the single <see cref="Venue.Domain.Entities.Reservation"/>
/// row for a booking's entire lifecycle, in <see cref="Venue.Domain.Entities.ReservationStatus.Draft"/>
/// (Decision Register D-01, 2026-08-07 changelog entry). <paramref name="BookerContactId"/>/
/// <paramref name="PayerContactId"/> default to <paramref name="CustomerContactId"/> when omitted —
/// the common case where the customer books and pays for themself; pass them explicitly when the
/// booker or payer is a distinct Contact (Release 1 mandatory scenario: guardian and payer as
/// different contacts). When supplied, <paramref name="IdempotencyKey"/> binds this draft intent
/// to one durable Venue receipt; reusing it with different draft data returns a conflict.
/// </summary>
/// <param name="ResourceId">Encrypted target resource identifier.</param>
/// <param name="CustomerContactId">Encrypted customer contact identifier.</param>
/// <param name="BookerContactId">Optional encrypted booker contact identifier; defaults to customer.</param>
/// <param name="PayerContactId">Optional encrypted payer contact identifier; defaults to customer.</param>
/// <param name="RequestedStartUtc">Requested reservation start timestamp in UTC.</param>
/// <param name="RequestedEndUtc">Requested reservation end timestamp in UTC.</param>
/// <param name="Quantity">Requested capacity quantity.</param>
/// <param name="IdempotencyKey">Optional client idempotency key.</param>
public sealed record CreateBookingDraftCommand(
    string ResourceId,
    string CustomerContactId,
    string? BookerContactId,
    string? PayerContactId,
    DateTime RequestedStartUtc,
    DateTime RequestedEndUtc,
    int Quantity,
    string? IdempotencyKey = null
) : ICommand<string>, IRequireFeature, IInvalidatesCache, IIdempotentCommand
{
    /// <summary>Gets the resolved idempotency key for the draft creation request.</summary>
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);

    /// <summary>Gets a value indicating whether durable module receipt persistence handles idempotency.</summary>
    public bool UsesModuleReceiptStore => true;

    /// <summary>Gets the feature flag required to execute this command.</summary>
    public string RequiredFeatureName => "Venue.Enabled";

    /// <summary>Gets cache key prefixes invalidated upon successful draft creation.</summary>
    public string[] CachePrefixesToInvalidate => ["Reservations:"];
}
