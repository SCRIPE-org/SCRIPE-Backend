using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Query for GET /api/v1/account/preferences (Page 7: Workstation, Theme, Density & Regional Formatting).
/// </summary>
public sealed record GetAccountPreferencesQuery()
    : IQuery<Result<AccountPreferencesDto>>,
        ISovereignSelfAccountRequest;
