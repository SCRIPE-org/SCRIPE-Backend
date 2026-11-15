using Core.Application.Common;
using Identity.Domain.Entities;

namespace Identity.Application.Queries.OAuthApplication;

/// <summary>
/// Get OAuth application by SAML Service Provider Entity ID (issuer).
/// </summary>
public sealed record GetOAuthApplicationBySamlIssuerQuery(string Issuer)
    : IQuery<Result<global::Identity.Domain.Entities.OAuthApplication>>;
