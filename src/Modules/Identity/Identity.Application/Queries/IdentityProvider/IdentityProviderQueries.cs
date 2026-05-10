using Core.Application.Abstractions;
using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Identity.Application.DTOs.IdentityProvider;

namespace Identity.Application.Queries.IdentityProvider;

/// <summary>
/// Get paginated list of identity providers for the current user's tenant scope.
/// </summary>
public sealed record GetIdentityProvidersQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null
) : IQuery<PagedResult<IdentityProviderListResponse>>;

/// <summary>
/// Get identity provider by encrypted ID.
/// </summary>
public sealed record GetIdentityProviderByIdQuery(string Id) : IQuery<IdentityProviderResponse>;
