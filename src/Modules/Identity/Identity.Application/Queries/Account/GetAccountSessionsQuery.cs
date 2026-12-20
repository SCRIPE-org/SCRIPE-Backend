using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Query for GET /api/v1/account/sessions (Page 3: Active Workstations & Sessions).
/// </summary>
public sealed record GetAccountSessionsQuery()
    : IQuery<Result<AccountSessionsDto>>,
        ISovereignSelfAccountRequest;
