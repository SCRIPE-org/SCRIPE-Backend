using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Commands.Account;

/// <summary>
/// Command for PUT /api/v1/account/security.
/// Handles 15-minute Biometric Sudo elevation, CIDR allowlist updates, and Emergency Account Lockdown.
/// </summary>
public sealed record UpdateAccountSecurityCommand(UpdateAccountSecurityRequest Payload)
    : ICommand<AccountSecurityDto>,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}




