using AstraFlow.Mediator;
using Core.Application.Common;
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
public sealed record GetOAuthApplicationByIdQuery(string Id)
    : IQuery<Result<OAuthApplicationResponse>>;

/// <summary>
/// Resolve an OAuth application for an authenticated OIDC principal. Platform-wide
/// applications are visible to every tenant; tenant-owned applications are visible only
/// to users whose authenticated tenant matches.
/// </summary>
public sealed record GetOAuthApplicationByClientIdQuery(string ClientId, Guid? UserTenantId)
    : IQuery<Result<global::Identity.Domain.Entities.OAuthApplication>>;

/// <summary>
/// Get OAuth application by SAML Service Provider Entity ID (issuer).
/// </summary>
public sealed record GetOAuthApplicationBySamlIssuerQuery(string Issuer)
    : IQuery<Result<global::Identity.Domain.Entities.OAuthApplication>>;
