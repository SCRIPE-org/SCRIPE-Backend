using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Stop impersonating and return to the original admin session.
/// Reads the ImpersonatorAdminId from the current refresh token to restore the original admin.
/// Client IP and DeviceInfo are auto-populated from ICurrentUser (HttpContext).
/// </summary>
public sealed record StopImpersonationCommand(string RefreshToken)
    : ICommand<TokenResponse>,
        IInvalidatesCache,
        IIdempotentCommand,
        IContainsSecretsInResponse
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when administrator impersonation ends.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["Auth:", "Admin:", "AccountDossier:", "AuthorizedNavigation:"];
}
