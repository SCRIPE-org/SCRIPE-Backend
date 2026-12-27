using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Behaviors;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Command payload record used to disable two-factor authentication for an operator.
/// Requires cryptographic session-bound Sudo step-up verification.
/// </summary>
public sealed record Disable2FACommand(Guid UserId, string? Password, string? TwoFactorCode = null)
    : ICommand<bool>,
        IInvalidatesCache,
        IIdempotentCommand,
        ISovereignSudoProtectedCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <inheritdoc />
    public string? StepUpToken => null;

    /// <inheritdoc />
    public bool EnforceStrictStepUp => true;

    /// <summary>Gets the cache key prefixes invalidated when user 2FA is disabled.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:", "User:", "AccountDossier:"];
}
