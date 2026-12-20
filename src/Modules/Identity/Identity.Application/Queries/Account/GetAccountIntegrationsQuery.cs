using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Query for GET /api/v1/account/integrations (Page 9: Connected SSO & Personal Access Tokens).
/// </summary>
public sealed record GetAccountIntegrationsQuery()
    : IQuery<Result<AccountIntegrationsDto>>,
        ISovereignSelfAccountRequest;
