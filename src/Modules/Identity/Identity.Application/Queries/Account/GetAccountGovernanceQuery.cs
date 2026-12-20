using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Query for GET /api/v1/account/governance (Page 5: Roles, Permissions & Access Scope).
/// </summary>
public sealed record GetAccountGovernanceQuery()
    : IQuery<Result<AccountGovernanceDto>>,
        ISovereignSelfAccountRequest;
