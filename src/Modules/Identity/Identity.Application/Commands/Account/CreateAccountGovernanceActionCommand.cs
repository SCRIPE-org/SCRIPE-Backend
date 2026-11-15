using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command for POST /api/v1/account/governance/actions.
/// </summary>
/// <param name="Payload">Governance action request payload.</param>
public sealed record CreateAccountGovernanceActionCommand(
    CreateAccountGovernanceActionRequest Payload
) : ICommand<AccountDelegationItemDto>, IIdempotentCommand, IInvalidatesCache
{
    /// <summary>Gets the idempotency key for this request.</summary>
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();

    /// <summary>Gets the cache key prefixes invalidated when account governance changes.</summary>
    public string[] CachePrefixesToInvalidate => ["AccountGovernance:", "AccountContext:"];
}
