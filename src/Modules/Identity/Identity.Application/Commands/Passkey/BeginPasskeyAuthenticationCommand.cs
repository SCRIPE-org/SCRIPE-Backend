using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Passkey;

/// <summary>
/// Begin passkey authentication — generates a challenge and returns
/// PublicKeyCredentialRequestOptions for navigator.credentials.get().
/// No auth required (this IS the login endpoint).
/// </summary>
/// <param name="Identifier">Optional email/username for non-discoverable flow.</param>
/// <param name="TenantId">Optional tenant-scoped login identifier.</param>
public sealed record BeginPasskeyAuthenticationCommand(string? Identifier, string? TenantId)
    : ICommand<PasskeyAuthenticationOptions>,
        IInvalidatesCache,
        IIdempotentCommand,
        IPreAuthRlsRequest
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a passkey challenge begins.</summary>
    public string[] CachePrefixesToInvalidate => ["Passkeys:", "Auth:"];
}
