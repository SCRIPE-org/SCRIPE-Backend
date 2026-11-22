using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters non-deleted <see cref="Permission"/> entities that have any required module tag.
/// </summary>
public sealed class PermissionModuleTaggedSpec : Specification<Permission>
{
    /// <summary>
    /// Builds the predicate expression matching non-deleted permissions associated with a module.
    /// </summary>
    /// <returns>An expression matching module-tagged <see cref="Permission"/> entities.</returns>
    public override Expression<Func<Permission, bool>> ToExpression() =>
        p => p.RequiredModule != null && !p.IsDeleted;
}
