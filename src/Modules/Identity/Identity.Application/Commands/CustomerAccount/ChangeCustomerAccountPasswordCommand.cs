using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.CustomerAccount;

/// <summary>
/// Authenticated self-service password change command for customer accounts returning rotated session tokens.
/// </summary>
public sealed record ChangeCustomerAccountPasswordCommand(
    string CurrentPassword,
    string NewPassword,
    string? ConfirmPassword = null,
    string? TwoFactorCode = null,
    string? RefreshToken = null,
    string? DeviceInfo = null,
    string? IpAddress = null
) : ICommand<TokenResponse>, IInvalidatesCache, IIdempotentCommand, IContainsSecretsInResponse
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when a customer account password changes.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:", "CustomerAccount:"];
}
