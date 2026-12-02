using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Completes a forced first-login password change for an authenticated administrator
/// whose account has <c>MustChangePassword = true</c> (<c>mcp=true</c>), clearing the flag
/// and rotating session tokens in-place without terminating the active session.
/// </summary>
/// <param name="NewPassword">New password complying with tenant/platform password policy.</param>
/// <param name="ConfirmPassword">Confirmation password matching <paramref name="NewPassword"/>.</param>
/// <param name="RefreshToken">Optional current refresh token for atomic in-session rotation.</param>
/// <param name="DeviceInfo">Optional client User-Agent metadata.</param>
/// <param name="IpAddress">Optional client IP address.</param>
public sealed record ForceChangePasswordCommand(
    string NewPassword,
    string ConfirmPassword,
    string? RefreshToken = null,
    string? DeviceInfo = null,
    string? IpAddress = null
) : ICommand<TokenResponse>, IInvalidatesCache, IIdempotentCommand, IContainsSecretsInResponse
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when an administrator completes forced password rotation.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["Auth:", "Admin:", "AccountDossier:", "AuthorizedNavigation:"];
}
