using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

// ─── Permission Scoping ─────────────────────────────────────────

/// <summary>
/// Filters permissions by resource name.
/// Replaces: .Where(p => p.Resource == resource)
/// </summary>
public sealed class PermissionByResourceSpec : Specification<Permission>
{
    private readonly string _resource;

    public PermissionByResourceSpec(string resource) => _resource = resource;

    public override Expression<Func<Permission, bool>> ToExpression() =>
        p => p.Resource == _resource;
}

/// <summary>
/// Filters permissions by resource and action (unique code).
/// Replaces: .Where(p => p.Resource == resource && p.Action == action)
/// </summary>
public sealed class PermissionByCodeSpec : Specification<Permission>
{
    private readonly string _resource;
    private readonly string _action;

    public PermissionByCodeSpec(string resource, string action)
    {
        _resource = resource;
        _action = action;
    }

    public override Expression<Func<Permission, bool>> ToExpression() =>
        p => p.Resource == _resource && p.Action == _action;
}

/// <summary>
/// Filters permissions by category.
/// Replaces: .Where(p => p.Category == category)
/// </summary>
public sealed class PermissionByCategorySpec : Specification<Permission>
{
    private readonly string _category;

    public PermissionByCategorySpec(string category) => _category = category;

    public override Expression<Func<Permission, bool>> ToExpression() =>
        p => p.Category == _category;
}

/// <summary>
/// Filters permissions by required module.
/// Replaces: .Where(p => p.RequiredModule == module && !p.IsDeleted)
/// </summary>
public sealed class PermissionByModuleSpec : Specification<Permission>
{
    private readonly string _module;

    public PermissionByModuleSpec(string module) => _module = module;

    public override Expression<Func<Permission, bool>> ToExpression() =>
        p => p.RequiredModule == _module && !p.IsDeleted;
}

/// <summary>
/// Filters to permissions that have any module tag.
/// Replaces: .Where(p => p.RequiredModule != null && !p.IsDeleted)
/// </summary>
public sealed class PermissionModuleTaggedSpec : Specification<Permission>
{
    public override Expression<Func<Permission, bool>> ToExpression() =>
        p => p.RequiredModule != null && !p.IsDeleted;
}
