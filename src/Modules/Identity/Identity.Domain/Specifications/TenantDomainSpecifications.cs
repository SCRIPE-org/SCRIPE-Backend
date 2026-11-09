using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

// ─── Tenant Domain Specifications ───────────────────────────────

/// <summary>
/// Filters tenant domains by normalized domain name.
/// Replaces: .Where(d => d.Domain.ToLower() == normalized)
/// </summary>
public sealed class TenantDomainByDomainSpec : Specification<TenantDomain>
{
    private readonly string _normalized;

    public TenantDomainByDomainSpec(string domain) =>
        _normalized = domain.Trim().ToLowerInvariant();

    public override Expression<Func<TenantDomain, bool>> ToExpression() =>
        d => d.Domain.ToLower() == _normalized && !d.IsDeleted;
}

/// <summary>
/// Filters tenant domains by tenant ID.
/// Replaces: .Where(d => d.TenantId == tenantId)
/// </summary>
public sealed class TenantDomainByTenantSpec : Specification<TenantDomain>
{
    private readonly Guid _tenantId;

    public TenantDomainByTenantSpec(Guid tenantId) => _tenantId = tenantId;

    public override Expression<Func<TenantDomain, bool>> ToExpression() =>
        d => d.TenantId == _tenantId && !d.IsDeleted;
}

/// <summary>
/// Filters tenant domains by type (auto/custom).
/// Replaces: .Where(d => d.Type == type)
/// </summary>
public sealed class TenantDomainByTypeSpec : Specification<TenantDomain>
{
    private readonly string _type;

    public TenantDomainByTypeSpec(string type) => _type = type;

    public override Expression<Func<TenantDomain, bool>> ToExpression() =>
        d => d.Type == _type && !d.IsDeleted;
}

/// <summary>
/// Filters custom tenant domains for a specific tenant.
/// Replaces: .Where(d => d.TenantId == tenantId && d.Type == "custom")
/// </summary>
public sealed class TenantDomainCustomByTenantSpec : Specification<TenantDomain>
{
    private readonly Guid _tenantId;

    public TenantDomainCustomByTenantSpec(Guid tenantId) => _tenantId = tenantId;

    public override Expression<Func<TenantDomain, bool>> ToExpression() =>
        d => d.TenantId == _tenantId && d.Type == "custom" && !d.IsDeleted;
}
