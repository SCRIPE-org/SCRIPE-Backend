using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Venue.Application.Commands;

/// <summary>
/// Operator command to revoke any active guest access link for a reservation.
/// </summary>
/// <param name="EncryptedReservationId">Encrypted identifier of the target reservation.</param>
/// <param name="Reason">Optional operator reason recorded with the revocation.</param>
public sealed record RevokeGuestAccessCommand(string EncryptedReservationId, string? Reason = null)
    : ICommand<bool>,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets the resolved idempotency key for guest access revocation.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets a value indicating whether durable module receipt persistence handles idempotency.</summary>
    public bool UsesModuleReceiptStore => false;

    /// <summary>Gets cache key prefixes invalidated upon revoking active guest access.</summary>
    public string[] CachePrefixesToInvalidate => ["GuestAccess:"];
}
