using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to disable two-factor authentication for an administrator.
/// </summary>
public sealed record Disable2FACommand(Guid AdminId, string Password, string TwoFactorCode)
    : ICommand<bool>,
        IInvalidatesCache,
        IIdempotentCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when admin 2FA is disabled.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:", "Admin:", "AccountDossier:"];
}
