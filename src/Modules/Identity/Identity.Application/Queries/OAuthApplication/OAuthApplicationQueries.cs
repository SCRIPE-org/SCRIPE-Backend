using Core.Application.Common;
using AstraFlow.Mediator;
using Identity.Application.DTOs.OAuthApplication;
using Identity.Domain.Entities;

namespace Identity.Application.Queries.OAuthApplication;

/// <summary>
/// Get paginated list of OAuth applications for the current user's tenant scope.
/// </summary>
public sealed record GetOAuthApplicationsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null
) : IQuery<Result<PagedResult<OAuthApplicationListResponse>>>;

/// <summary>
/// Get OAuth application by encrypted ID.
/// </summary>
public sealed record GetOAuthApplicationByIdQuery(string Id) : IQuery<Result<OAuthApplicationResponse>>;

/// <summary>
/// Get OAuth application by client ID.
/// </summary>
public sealed record GetOAuthApplicationByClientIdQuery(string ClientId) : IQuery<Result<global::Identity.Domain.Entities.OAuthApplication>>;

/// <summary>
/// Get OAuth application by SAML Service Provider Entity ID (issuer).
/// </summary>
public sealed record GetOAuthApplicationBySamlIssuerQuery(string Issuer) : IQuery<Result<global::Identity.Domain.Entities.OAuthApplication>>;
