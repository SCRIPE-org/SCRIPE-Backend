using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Verifies a magic-link login token and issues JWT tokens on success.
/// The raw token arrives from the URL; only its SHA256 hash is compared.
/// </summary>
/// <param name="Token">Raw single-use magic-link token from the e-mailed URL.</param>
/// <param name="TenantId">Optional encrypted tenant id (workspace picker / tenant-domain link). Empty = platform / discovery.</param>
/// <param name="DeviceInfo">Optional client device metadata stored on the refresh token.</param>
/// <param name="IpAddress">Client IP (set by the controller).</param>
/// <param name="StaySignedIn">Whether to issue a long-lived (7 day) persistent refresh token; echoed in the response and carried through the 2FA pending ticket.</param>
/// <param name="IsPlatformAdmin">When true (and <paramref name="TenantId"/> is empty), explicitly targets the platform workspace from a multi-workspace picker.</param>
public sealed record VerifyMagicLinkLoginCommand(
    string Token,
    string? TenantId = null,
    string? DeviceInfo = null,
    string? IpAddress = null,
    bool StaySignedIn = false,
    bool IsPlatformAdmin = false
)
    : ICommand<TokenResponse>,
        IInvalidatesCache,
        IIdempotentCommand,
        IContainsSecretsInResponse,
        IPreAuthRlsRequest
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when magic-link login completes.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:", "Admin:", "AuthorizedNavigation:"];
}
