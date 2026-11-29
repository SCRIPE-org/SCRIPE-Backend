using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Identity.Application.Behaviors;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Command to reset another administrator's MFA factors (TOTP + backup codes, and optionally
/// passkeys), force MFA re-enrollment on next login, and revoke all active sessions.
/// </summary>
public sealed record ResetAdminMfaCommand(
    string AdminId,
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
    public string[] CachePrefixesToInvalidate => ["Admin:", "Admins:", "Auth:", "Sudo:"];
}
