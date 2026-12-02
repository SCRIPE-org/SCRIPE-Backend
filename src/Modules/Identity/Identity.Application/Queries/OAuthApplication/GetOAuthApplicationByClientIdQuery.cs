using Core.Application.Common;
using Identity.Domain.Entities;

namespace Identity.Application.Queries.OAuthApplication;

/// <summary>
/// Resolve an OAuth application for an authenticated OIDC principal. Platform-wide
/// applications are visible to every tenant; tenant-owned applications are visible only
/// to users whose authenticated tenant matches.
/// </summary>
public sealed record GetOAuthApplicationByClientIdQuery(string ClientId, Guid? UserTenantId)
    : IQuery<Result<global::Identity.Domain.Entities.OAuthApplication>>;
