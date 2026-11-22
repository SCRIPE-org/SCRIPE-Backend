using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="RolePermission"/> entities that are not soft-deleted.
/// </summary>
public sealed class ActiveRolePermissionSpec : Specification<RolePermission>
{
    /// <summary>
    /// Builds the predicate expression matching non-deleted role permission assignments.
    /// </summary>
    /// <returns>An expression matching active <see cref="RolePermission"/> entities.</returns>
    public override Expression<Func<RolePermission, bool>> ToExpression() => rp => !rp.IsDeleted;
}
