using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Verifies a magic-link login token and issues JWT tokens on success.
/// The raw token arrives from the URL; only its SHA256 hash is compared.
/// </summary>
public sealed record VerifyMagicLinkLoginCommand(
    string Token,
    string? TenantId = null,
    string? DeviceInfo = null,
    string? IpAddress = null
) : ICommand<TokenResponse>, IInvalidatesCache, IIdempotentCommand, IContainsSecretsInResponse
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when magic-link login completes.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:", "Admin:", "AuthorizedNavigation:"];
}
