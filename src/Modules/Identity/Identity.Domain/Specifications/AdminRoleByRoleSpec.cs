using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="AdminRole"/> entities by role ID.
/// </summary>
public sealed class AdminRoleByRoleSpec : Specification<AdminRole>
{
    private readonly Guid _roleId;

    /// <summary>
    /// Initializes a new instance of <see cref="AdminRoleByRoleSpec"/>.
    /// </summary>
    /// <param name="roleId">The role identifier to match.</param>
    public AdminRoleByRoleSpec(Guid roleId) => _roleId = roleId;

    /// <summary>
    /// Builds the predicate expression matching admin assignments for the specified role.
    /// </summary>
    /// <returns>An expression matching <see cref="AdminRole"/> entities by role ID.</returns>
    public override Expression<Func<AdminRole, bool>> ToExpression() => ar => ar.RoleId == _roleId;
}
