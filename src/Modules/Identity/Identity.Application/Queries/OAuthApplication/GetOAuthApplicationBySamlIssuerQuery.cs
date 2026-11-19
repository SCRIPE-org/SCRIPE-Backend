using Core.Application.Common;
using Identity.Domain.Entities;

namespace Identity.Application.Queries.OAuthApplication;

/// <summary>
/// Get OAuth application by SAML Service Provider Entity ID (issuer), scoped to platform-wide
/// apps or apps owned by <paramref name="UserTenantId"/>.
/// </summary>
public sealed record GetOAuthApplicationBySamlIssuerQuery(string Issuer, Guid? UserTenantId = null)
    : IQuery<Result<global::Identity.Domain.Entities.OAuthApplication>>;
