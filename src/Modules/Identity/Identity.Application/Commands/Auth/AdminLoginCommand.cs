using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Admin login command.
/// </summary>
/// <param name="Identifier">Admin username or email address.</param>
/// <param name="Password">Plaintext password credential.</param>
/// <param name="TenantId">Optional encrypted tenant identifier for tenant-scoped login.</param>
/// <param name="DeviceInfo">Optional client device metadata.</param>
/// <param name="IpAddress">Optional client IP address.</param>
/// <param name="IsPlatformAdmin">When true, skips workspace discovery and authenticates directly against Platform Administration.</param>
/// <param name="StaySignedIn">Whether to issue a long-lived persistent refresh token.</param>
/// <param name="BreakGlass">Explicit break-glass local login request for eligible owners in SsoOnly tenants.</param>
/// <param name="RequestOrigin">Browser Origin header captured by the host controller for origin-boundary validation.</param>
public sealed record AdminLoginCommand(
    string Identifier,
    string Password,
    string? TenantId,
    string? DeviceInfo,
    string? IpAddress,
    bool IsPlatformAdmin = false,
    bool StaySignedIn = false,
    bool BreakGlass = false,
    string? RequestOrigin = null
)
    : ICommand<TokenResponse>,
        IInvalidatesCache,
        IIdempotentCommand,
        IContainsSecretsInResponse,
        IPreAuthRlsRequest
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated on administrator login.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:", "Admin:", "AuthorizedNavigation:"];
}
