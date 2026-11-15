using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Remove a passkey. Requires step-up authentication (recent JWT or 2FA).
/// </summary>
public sealed record RemovePasskeyCommand(Guid PasskeyId)
    : ICommand,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a passkey is removed.</summary>
    public string[] CachePrefixesToInvalidate => ["Passkeys:", "Auth:", "Admin:", "AccountDossier:"];
}
