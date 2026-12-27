using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Identity.Application.Behaviors;

namespace Identity.Application.Commands.User;

/// <summary>
/// Command to reset another operator's MFA factors (TOTP + backup codes, and optionally
/// passkeys), force MFA re-enrollment on next login, and revoke all active sessions.
/// </summary>
public sealed record ResetUserMfaCommand(
    string UserId,
    string? Reason = null,
    bool RevokePasskeys = false
) : ICommand, IInvalidatesCache, IIdempotentCommand, ISovereignSudoProtectedCommand
{
    /// <inheritdoc />
    public string? StepUpToken { get; init; }

    /// <inheritdoc />
    public bool EnforceStrictStepUp => true;

    /// <inheritdoc />
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <inheritdoc />
    public string[] CachePrefixesToInvalidate => ["User:", "Users:", "Auth:", "Sudo:"];
}
