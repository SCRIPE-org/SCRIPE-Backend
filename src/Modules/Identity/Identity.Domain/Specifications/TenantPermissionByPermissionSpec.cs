using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="TenantPermission"/> entities by permission ID.
/// </summary>
public sealed class TenantPermissionByPermissionSpec : Specification<TenantPermission>
{
    private readonly Guid _permissionId;

    /// <summary>
    /// Initializes a new instance of <see cref="TenantPermissionByPermissionSpec"/>.
    /// </summary>
    /// <param name="permissionId">The permission identifier to match.</param>
    public TenantPermissionByPermissionSpec(Guid permissionId) => _permissionId = permissionId;

    /// <summary>
    /// Builds the predicate expression matching tenant grants for the specified permission.
    /// </summary>
    /// <returns>An expression matching <see cref="TenantPermission"/> entities by permission ID.</returns>
    public override Expression<Func<TenantPermission, bool>> ToExpression() =>
        tp => tp.PermissionId == _permissionId;
}
