using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters system-level <see cref="Role"/> entities (not bound to a tenant).
/// </summary>
public sealed class SystemRoleSpec : Specification<Role>
{
    /// <summary>
    /// Builds the predicate expression matching system-level roles without a tenant ID.
    /// </summary>
    /// <returns>An expression matching system-level <see cref="Role"/> entities.</returns>
    public override Expression<Func<Role, bool>> ToExpression() => r => r.TenantId == null;
}
