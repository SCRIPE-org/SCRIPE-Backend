using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command for DELETE /api/v1/account/governance/delegations/{delegationId}.
/// </summary>
public sealed record RevokeAccountDelegationCommand(string EncryptedDelegationId)
    : ICommand,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}




