using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="User"/> entities that are system-level super users (<c>IsSuperUser</c> and <c>TenantId</c> is null).
/// </summary>
public sealed class SystemUserSpec : Specification<global::Identity.Domain.Entities.User>
{
    /// <summary>
    /// Builds the predicate expression matching platform-wide system super users.
    /// </summary>
    /// <returns>An expression matching system-level super <see cref="User"/> entities.</returns>
    public override Expression<Func<global::Identity.Domain.Entities.User, bool>> ToExpression() =>
        a => a.IsSuperUser && a.TenantId == null;
}
