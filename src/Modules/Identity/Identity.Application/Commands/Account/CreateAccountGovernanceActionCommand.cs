using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.Abstractions;
using Identity.Application.Behaviors;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command for POST /api/v1/account/governance/actions.
/// Requires cryptographic session-bound Sudo step-up verification.
/// </summary>
/// <param name="Payload">Governance action request payload.</param>
public sealed record CreateAccountGovernanceActionCommand(
    CreateAccountGovernanceActionRequest Payload
)
    : ICommand<AccountDelegationItemDto>,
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

    /// <summary>Gets the cache key prefixes invalidated when account governance changes.</summary>
    public string[] CachePrefixesToInvalidate => ["AccountGovernance:", "AccountContext:"];
}
