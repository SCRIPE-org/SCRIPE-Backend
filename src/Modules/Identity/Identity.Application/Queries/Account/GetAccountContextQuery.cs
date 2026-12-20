using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Query for GET /api/v1/account/context.
/// </summary>
public sealed record GetAccountContextQuery
    : IQuery<Result<AccountContextDto>>,
        ISovereignSelfAccountRequest;
