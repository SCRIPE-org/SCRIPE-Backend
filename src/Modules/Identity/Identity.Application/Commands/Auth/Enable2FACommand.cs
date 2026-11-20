using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to enable two-factor authentication for an administrator.
/// </summary>
public sealed record Enable2FACommand(Guid AdminId)
    : ICommand<Enable2FAResult>,
        IRequireFeature,
        IInvalidatesCache,
        IIdempotentCommand,
        IContainsSecretsInResponse
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when admin 2FA setup is initiated.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:", "Admin:", "AccountDossier:"];

    /// <summary>Gets the required feature gate name.</summary>
    public string RequiredFeatureName => "Identity.2FA.Enabled";
}
