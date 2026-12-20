using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Query for GET /api/v1/account/dossier (Page 1: Personal Profile & Dynamic Custom Fields).
/// </summary>
public sealed record GetAccountDossierQuery()
    : IQuery<Result<AccountDossierDto>>,
        ISovereignSelfAccountRequest;
