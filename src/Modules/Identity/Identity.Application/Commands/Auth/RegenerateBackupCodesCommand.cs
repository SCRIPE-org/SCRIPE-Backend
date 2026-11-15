using AstraFlow.Mediator;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Auth;

/// <summary>
/// Regenerate 2FA backup codes for the current admin.
/// Requires a valid 2FA code to confirm identity.
/// Returns the new set of plain-text backup codes.
/// </summary>
public sealed record RegenerateBackupCodesCommand(Guid AdminId, string TwoFactorCode)
    : ICommand<IReadOnlyList<string>>,
        IInvalidatesCache,
        IIdempotentCommand,
        IContainsSecretsInResponse
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when 2FA backup codes are regenerated.</summary>
    public string[] CachePrefixesToInvalidate => ["Auth:", "Admin:", "AccountDossier:"];
}
