using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.CustomerAccount;

/// <summary>
/// Completes a mandatory first-login password change for an authenticated end-user whose
/// account has <c>MustChangePassword = true</c> (<c>mcp=true</c>), rotating session tokens in-place.
/// </summary>
public sealed record ForceCustomerAccountChangePasswordCommand(
    string NewPassword,
    string ConfirmPassword,
    string? RefreshToken = null,
    string? DeviceInfo = null,
    string? IpAddress = null
) : ICommand<TokenResponse>, IInvalidatesCache, IIdempotentCommand, IContainsSecretsInResponse
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a user completes forced password rotation.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:", "CustomerAccount:"];
}
