using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;
using Identity.Application.Behaviors;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command for DELETE /api/v1/account/governance/delegations/{delegationId}.
/// Requires cryptographic session-bound Sudo step-up verification.
/// </summary>
/// <param name="EncryptedDelegationId">Encrypted identifier of the delegation to revoke.</param>
public sealed record RevokeAccountDelegationCommand(string EncryptedDelegationId)
    : ICommand,
        IIdempotentCommand,
        IInvalidatesCache,
        ISovereignSudoProtectedCommand,
        ISovereignSelfAccountRequest
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <inheritdoc />
    public string? StepUpToken => null;

    /// <inheritdoc />
    public bool EnforceStrictStepUp => true;

    /// <summary>Gets the cache key prefixes invalidated when an authority delegation is revoked.</summary>
    public string[] CachePrefixesToInvalidate => ["AccountGovernance:", "AccountContext:"];
}
