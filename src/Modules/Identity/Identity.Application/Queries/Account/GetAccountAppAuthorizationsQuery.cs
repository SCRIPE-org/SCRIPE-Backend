using AstraFlow.Mediator;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Queries.Account;

/// <summary>
/// Lists active permanent OAuth/OIDC app authorizations owned by the current signed-in
/// <c>User</c> or <c>CustomerAccount</c> principal (scoped to subject, principal family, and tenant).
/// </summary>
public sealed record GetAccountAppAuthorizationsQuery()
    : IQuery<Result<IReadOnlyList<AccountAppAuthorizationDto>>>,
        ISovereignSelfAccountRequest;
