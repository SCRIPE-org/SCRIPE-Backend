using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Refresh token command.
/// </summary>
public sealed record RefreshTokenCommand(
    string RefreshToken,
    string? DeviceInfo,
    string? IpAddress,
    string? RequestOrigin = null,
    string? ExpectedPrincipalType = null
)
    : ICommand<TokenResponse>,
        IInvalidatesCache,
        IIdempotentCommand,
        IContainsSecretsInResponse,
        IPreAuthRlsRequest
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a session token is refreshed.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:"];
}
