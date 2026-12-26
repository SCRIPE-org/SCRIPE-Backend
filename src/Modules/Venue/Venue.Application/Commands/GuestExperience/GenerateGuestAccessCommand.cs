using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Venue.Application.DTOs;

namespace Venue.Application.Commands;

/// <summary>
/// Operator command to generate or regenerate a secure guest access link for a reservation.
/// </summary>
/// <param name="EncryptedReservationId">Encrypted identifier of the target reservation.</param>
public sealed record GenerateGuestAccessCommand(string EncryptedReservationId)
    : ICommand<GenerateGuestAccessResponse>,
        IInvalidatesCache,
        IRequireFeature,
        IIdempotentCommand,
        IContainsSecretsInResponse
{
    /// <summary>Gets the feature flag required to execute this command.</summary>
    public string RequiredFeatureName => "Venue.Enabled";

    /// <summary>Gets the resolved idempotency key for guest access generation.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets a value indicating whether durable module receipt persistence handles idempotency.</summary>
    public bool UsesModuleReceiptStore => false;

    /// <summary>Gets cache key prefixes invalidated upon generating a guest access token.</summary>
    public string[] CachePrefixesToInvalidate => ["GuestAccess:"];
}
