using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Query for GET /api/v1/account/activity (Page 4: Personal Security & Audit Log).
/// </summary>
public sealed record GetAccountActivityQuery(
    string? Search = null,
    string? Category = null,
    int PageSize = 50
) : IQuery<Result<AccountActivityDto>>;



