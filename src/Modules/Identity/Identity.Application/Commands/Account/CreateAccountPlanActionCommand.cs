using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command for POST /api/v1/account/plan/actions.
/// Supports rotating the 6-digit Support Verification PIN or submitting an access/upgrade request.
/// </summary>
public sealed record CreateAccountPlanActionCommand(CreateAccountPlanActionRequest Payload)
    : ICommand<AccountPlanDto>,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}




