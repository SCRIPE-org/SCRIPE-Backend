using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="Admin"/> entities that have at least one active, non-deleted tenant super admin role.
/// </summary>
public sealed class AdminWithSuperAdminRoleSpec : Specification<global::Identity.Domain.Entities.User>
{
    /// <summary>
    /// Builds the predicate expression matching admins holding a non-deleted tenant super admin role.
    /// </summary>
    /// <returns>An expression matching <see cref="Admin"/> entities with a super admin role assignment.</returns>
    public override Expression<Func<global::Identity.Domain.Entities.User, bool>> ToExpression() =>
        a => a.AdminRoles.Any(ar => !ar.IsDeleted && ar.Role != null && ar.Role.IsTenantSuperAdmin);
}
