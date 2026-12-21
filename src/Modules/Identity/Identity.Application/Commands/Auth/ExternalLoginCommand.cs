using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command for external OAuth provider login.
/// </summary>
public sealed record ExternalLoginCommand(
    string Provider,
    string Token,
    string? DeviceInfo,
    string? IpAddress
)
    : ICommand<TokenResponse>,
        IInvalidatesCache,
        IIdempotentCommand,
        IContainsSecretsInResponse,
        IPreAuthRlsRequest
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated on external OAuth provider login.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:", "CustomerAccount:"];
}
