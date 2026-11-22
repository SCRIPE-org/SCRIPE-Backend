using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters non-deleted <see cref="TenantDomain"/> entities by domain type (<c>auto</c> or <c>custom</c>).
/// </summary>
public sealed class TenantDomainByTypeSpec : Specification<TenantDomain>
{
    private readonly string _type;

    /// <summary>
    /// Initializes a new instance of <see cref="TenantDomainByTypeSpec"/>.
    /// </summary>
    /// <param name="type">The domain classification type to match.</param>
    public TenantDomainByTypeSpec(string type) => _type = type;

    /// <summary>
    /// Builds the predicate expression matching non-deleted tenant domains of the specified type.
    /// </summary>
    /// <returns>An expression matching <see cref="TenantDomain"/> entities by type.</returns>
    public override Expression<Func<TenantDomain, bool>> ToExpression() =>
        d => d.Type == _type && !d.IsDeleted;
}
