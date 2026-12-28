using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.CustomerAccount;

/// <summary>
/// Customer account login command.
/// </summary>
public sealed record CustomerAccountLoginCommand(
    string Username,
    string Password,
    string? DeviceInfo,
    string? IpAddress,
    bool StaySignedIn = false,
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

    /// <summary>Gets the cache key prefixes invalidated on customer account login.</summary>
    public string[] CachePrefixesToInvalidate => ["CustomerAccount:", "Auth:"];
}
