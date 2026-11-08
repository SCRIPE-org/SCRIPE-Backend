using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command for POST /api/v1/account/governance/actions.
/// </summary>
public sealed record CreateAccountGovernanceActionCommand(
    CreateAccountGovernanceActionRequest Payload
) : ICommand<AccountDelegationItemDto>, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}




