using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="RolePermission"/> entities by role ID.
/// </summary>
public sealed class RolePermissionByRoleSpec : Specification<RolePermission>
{
    private readonly Guid _roleId;

    /// <summary>
    /// Initializes a new instance of <see cref="RolePermissionByRoleSpec"/>.
    /// </summary>
    /// <param name="roleId">The role identifier to match.</param>
    public RolePermissionByRoleSpec(Guid roleId) => _roleId = roleId;

    /// <summary>
    /// Builds the predicate expression matching permission assignments for the specified role.
    /// </summary>
    /// <returns>An expression matching <see cref="RolePermission"/> entities by role ID.</returns>
    public override Expression<Func<RolePermission, bool>> ToExpression() =>
        rp => rp.RoleId == _roleId;
}
