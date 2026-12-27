using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to enable two-factor authentication for an operator.
/// </summary>
public sealed record Enable2FACommand(Guid UserId)
    : ICommand<Enable2FAResult>,
        IInvalidatesCache,
        IIdempotentCommand,
        IContainsSecretsInResponse
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when user 2FA setup is initiated.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:", "User:", "AccountDossier:"];
}
