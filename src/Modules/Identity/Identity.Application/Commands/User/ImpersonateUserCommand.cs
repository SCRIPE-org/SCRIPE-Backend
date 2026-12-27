using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Behaviors;
using Identity.Application.DTOs.Auth;

namespace Identity.Application.Commands.User;

/// <summary>
/// Impersonate a user command.
/// Returns full TokenResponse (access + refresh) for CookieAuthMiddleware compatibility.
/// Client IP and DeviceInfo are auto-populated from ICurrentUser (HttpContext).
/// Requires cryptographic session-bound Sudo step-up verification.
/// </summary>
public sealed record ImpersonateUserCommand(string UserId, string? StepUpToken = null)
    : ICommand<TokenResponse>,
        IRequireFeature,
        IInvalidatesCache,
        IIdempotentCommand,
        IContainsSecretsInResponse,
        ISovereignSudoProtectedCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <inheritdoc />
    public bool EnforceStrictStepUp => true;

    /// <summary>Gets the cache key prefixes invalidated when operator impersonation starts.</summary>
    public string[] CachePrefixesToInvalidate =>
        ["Auth:", "User:", "AccountDossier:", "AuthorizedNavigation:"];

    /// <summary>Gets the required feature gate name.</summary>
    public string RequiredFeatureName => "Identity.Impersonation.Enabled";
}
