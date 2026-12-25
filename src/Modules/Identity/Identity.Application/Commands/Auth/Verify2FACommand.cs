using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to verify two-factor authentication during administrator login.
/// </summary>
public sealed record Verify2FACommand(
    string Identifier,
    string? Password,
    string TwoFactorCode,
    string? TenantId = null,
    string? TwoFactorPendingToken = null,
    bool StaySignedIn = false,
    string? ReturnOrigin = null,
    string? ReturnPath = null,
    string? RequestOrigin = null
)
    : ICommand<Verify2FAResult>,
        IInvalidatesCache,
        IIdempotentCommand,
        IContainsSecretsInResponse,
        IPreAuthRlsRequest
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when administrator 2FA login succeeds.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:", "Admin:", "AuthorizedNavigation:"];
}
