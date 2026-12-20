using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Query for GET /api/v1/account/security (Page 2: Password, 2FA, Passkeys & Account Lockdown).
/// </summary>
public sealed record GetAccountSecurityQuery()
    : IQuery<Result<AccountSecurityDto>>,
        ISovereignSelfAccountRequest;
