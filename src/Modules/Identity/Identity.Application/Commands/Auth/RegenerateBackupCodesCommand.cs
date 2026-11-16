using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Behaviors;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Regenerate 2FA backup codes for the current admin.
/// Requires cryptographic session-bound Sudo step-up verification and a valid 2FA code.
/// Returns the new set of plain-text backup codes.
/// </summary>
public sealed record RegenerateBackupCodesCommand(Guid AdminId, string TwoFactorCode)
    : ICommand<IReadOnlyList<string>>,
        IInvalidatesCache,
        IIdempotentCommand,
        IContainsSecretsInResponse,
        ISovereignSudoProtectedCommand
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <inheritdoc />
    public string? StepUpToken => null;

    /// <inheritdoc />
    public bool EnforceStrictStepUp => true;

    /// <summary>Gets the cache key prefixes invalidated when 2FA backup codes are regenerated.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:", "Admin:", "AccountDossier:"];
}
