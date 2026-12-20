using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Query for GET /api/v1/account/plan (Page 6: Organization Plan, Entitlements & Quotas).
/// </summary>
public sealed record GetAccountPlanQuery()
    : IQuery<Result<AccountPlanDto>>,
        ISovereignSelfAccountRequest;
