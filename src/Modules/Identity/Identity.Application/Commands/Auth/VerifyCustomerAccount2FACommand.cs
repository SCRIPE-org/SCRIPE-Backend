using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Verifies 2FA during login flow for customer accounts (both password-authenticated and passwordless
/// pending-ticket flows). Returns JWT tokens if successful.
/// </summary>
public sealed record VerifyCustomerAccount2FACommand(
    string Username,
    string? Password,
    string Code,
    string? TwoFactorPendingToken = null,
    bool StaySignedIn = false,
    string? ReturnOrigin = null,
    string? ReturnPath = null,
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

    /// <summary>Gets the cache key prefixes invalidated when customer account 2FA login completes.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:", "CustomerAccount:"];
}
