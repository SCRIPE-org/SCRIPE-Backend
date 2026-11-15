using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command for DELETE /api/v1/account/governance/delegations/{delegationId}.
/// </summary>
/// <param name="EncryptedDelegationId">Encrypted identifier of the delegation to revoke.</param>
public sealed record RevokeAccountDelegationCommand(string EncryptedDelegationId)
    : ICommand,
        IIdempotentCommand,
        IInvalidatesCache
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when an authority delegation is revoked.</summary>
    public string[] CachePrefixesToInvalidate => ["AccountGovernance:", "AccountContext:"];
}
