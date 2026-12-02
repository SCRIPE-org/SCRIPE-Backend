using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Begins an authenticated WebAuthn passkey Sudo step-up challenge strictly bound to the
/// caller's administrator identity under the <c>"sudo"</c> ceremony.
/// </summary>
public sealed record BeginSudoPasskeyCommand
    : ICommand<PasskeyAuthenticationOptions>,
        IInvalidatesCache,
        IContainsSecretsInResponse,
        IIdempotentCommand
{
    /// <summary>Gets or initializes the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a Sudo passkey challenge starts.</summary>
    public string[] CachePrefixesToInvalidate => ["Passkeys:", "Auth:"];
}
