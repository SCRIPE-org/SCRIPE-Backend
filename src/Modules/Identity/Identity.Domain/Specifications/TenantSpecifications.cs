using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

// ─── Hierarchy ──────────────────────────────────────────────────

/// <summary>
/// Filters tenants by parent tenant ID.
/// Replaces: .Where(t => t.ParentTenantId == parentId)
/// </summary>
public sealed class TenantByParentSpec : Specification<Tenant>
{
    private readonly Guid? _parentTenantId;

    public TenantByParentSpec(Guid? parentTenantId) => _parentTenantId = parentTenantId;

    public override Expression<Func<Tenant, bool>> ToExpression() =>
        t => t.ParentTenantId == _parentTenantId;
}

/// <summary>
/// Filters tenants within a hierarchy path prefix.
/// Replaces: .Where(t => t.HierarchyPath.StartsWith(prefix))
/// </summary>
public sealed class TenantInHierarchySpec : Specification<Tenant>
{
    private readonly string _hierarchyPrefix;

    public TenantInHierarchySpec(string hierarchyPrefix) => _hierarchyPrefix = hierarchyPrefix;

    public override Expression<Func<Tenant, bool>> ToExpression() =>
        t => t.HierarchyPath.StartsWith(_hierarchyPrefix);
}

/// <summary>
/// Filters tenants whose IDs are in an accessible set.
/// Replaces: .Where(t => tenantIds.Contains(t.Id))
/// </summary>
public sealed class TenantAccessibleSpec : Specification<Tenant>
{
    private readonly HashSet<Guid> _accessibleIds;

    public TenantAccessibleSpec(IEnumerable<Guid> accessibleIds) =>
        _accessibleIds = accessibleIds.ToHashSet();

    public override Expression<Func<Tenant, bool>> ToExpression() =>
        t => _accessibleIds.Contains(t.Id);
}

// ─── Search ─────────────────────────────────────────────────────

/// <summary>
/// Search tenants by name, code, or description.
/// </summary>
public sealed class TenantSearchSpec : Specification<Tenant>
{
    private readonly string _search;

    public TenantSearchSpec(string search) => _search = search.ToLowerInvariant();

    public override Expression<Func<Tenant, bool>> ToExpression() =>
        t =>
            t.Name.Contains(_search, StringComparison.OrdinalIgnoreCase)
            || t.Code.Contains(_search, StringComparison.OrdinalIgnoreCase)
            || (t.Description != null && t.Description.Contains(_search, StringComparison.OrdinalIgnoreCase));
}
