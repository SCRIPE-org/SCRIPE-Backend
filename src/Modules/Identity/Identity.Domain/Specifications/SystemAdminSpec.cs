using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="Admin"/> entities that are system-level super admins (<c>IsSuperAdmin</c> and <c>TenantId</c> is null).
/// </summary>
public sealed class SystemAdminSpec : Specification<global::Identity.Domain.Entities.User>
{
    /// <summary>
    /// Builds the predicate expression matching platform-wide system super admins.
    /// </summary>
    /// <returns>An expression matching system-level super <see cref="Admin"/> entities.</returns>
    public override Expression<Func<global::Identity.Domain.Entities.User, bool>> ToExpression() =>
        a => a.IsSuperAdmin && a.TenantId == null;
}
