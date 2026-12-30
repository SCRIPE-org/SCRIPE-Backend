using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Venue.Application.DTOs;

namespace Venue.Application.Commands;

/// <summary>
/// Operator command to dispatch a guest reservation link to the customer via email.
/// Non-blocking on failure — does not abort or rollback booking transactions.
/// </summary>
/// <param name="EncryptedReservationId">Encrypted identifier of the target reservation.</param>
/// <param name="RecipientEmail">Optional recipient email override; uses reservation customer email when omitted.</param>
public sealed record SendGuestLinkCommand(
    string EncryptedReservationId,
    string? RecipientEmail = null
) : ICommand<SendGuestLinkResponse>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    /// <summary>Gets the feature flag required to execute this command.</summary>
    public string RequiredFeatureName => "Venue.Enabled";

    /// <summary>Gets the resolved idempotency key for sending the guest link email.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets a value indicating whether durable module receipt persistence handles idempotency.</summary>
    public bool UsesModuleReceiptStore => false;

    /// <summary>Gets cache key prefixes invalidated when link generation refreshes guest access.</summary>
    public string[] CachePrefixesToInvalidate => ["GuestAccess:"];
}
