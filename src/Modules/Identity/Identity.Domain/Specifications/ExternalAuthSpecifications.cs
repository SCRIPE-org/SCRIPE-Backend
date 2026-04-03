using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

// ─── Identity Provider Specifications ───────────────────────────

/// <summary>
/// Filters identity providers by tenant ID.
/// Replaces: .Where(p => p.TenantId == tenantId)
/// </summary>
public sealed class IdentityProviderByTenantSpec : Specification<IdentityProvider>
{
    private readonly Guid? _tenantId;

    public IdentityProviderByTenantSpec(Guid? tenantId) => _tenantId = tenantId;

    public override Expression<Func<IdentityProvider, bool>> ToExpression() =>
        p => p.TenantId == _tenantId;
}

/// <summary>
/// Search identity providers by name, protocol, or button label.
/// </summary>
public sealed class IdentityProviderSearchSpec : Specification<IdentityProvider>
{
    private readonly string _search;

    public IdentityProviderSearchSpec(string search) => _search = search.ToLowerInvariant();

    public override Expression<Func<IdentityProvider, bool>> ToExpression() =>
        p =>
            p.Name.ToLower().Contains(_search)
            || p.Protocol.ToLower().Contains(_search)
            || (p.ButtonLabel != null && p.ButtonLabel.ToLower().Contains(_search));
}

// ─── OAuth Application Specifications ───────────────────────────

/// <summary>
/// Filters OAuth applications by tenant ID.
/// </summary>
public sealed class OAuthAppByTenantSpec : Specification<OAuthApplication>
{
    private readonly Guid? _tenantId;

    public OAuthAppByTenantSpec(Guid? tenantId) => _tenantId = tenantId;

    public override Expression<Func<OAuthApplication, bool>> ToExpression() =>
        a => a.TenantId == _tenantId;
}

/// <summary>
/// Search OAuth applications by display name or client ID.
/// </summary>
public sealed class OAuthAppSearchSpec : Specification<OAuthApplication>
{
    private readonly string _search;

    public OAuthAppSearchSpec(string search) => _search = search.ToLowerInvariant();

    public override Expression<Func<OAuthApplication, bool>> ToExpression() =>
        a =>
            a.DisplayName.ToLower().Contains(_search)
            || a.ClientId.ToLower().Contains(_search)
            || (a.Description != null && a.Description.ToLower().Contains(_search));
}
