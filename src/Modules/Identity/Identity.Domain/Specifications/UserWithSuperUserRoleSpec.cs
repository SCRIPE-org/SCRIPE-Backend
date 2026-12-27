using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="User"/> entities that have at least one active, non-deleted tenant super user role.
/// </summary>
public sealed class UserWithSuperUserRoleSpec : Specification<global::Identity.Domain.Entities.User>
{
    /// <summary>
    /// Builds the predicate expression matching users holding a non-deleted tenant super user role.
    /// </summary>
    /// <returns>An expression matching <see cref="User"/> entities with a super user role assignment.</returns>
    public override Expression<Func<global::Identity.Domain.Entities.User, bool>> ToExpression() =>
        a => a.UserRoles.Any(ar => !ar.IsDeleted && ar.Role != null && ar.Role.IsTenantSuperUser);
}
