using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters non-deleted <see cref="TenantDomain"/> entities by normalized domain name.
/// </summary>
public sealed class TenantDomainByDomainSpec : Specification<TenantDomain>
{
    private readonly string _normalized;

    /// <summary>
    /// Initializes a new instance of <see cref="TenantDomainByDomainSpec"/>.
    /// </summary>
    /// <param name="domain">The domain hostname to normalize and match.</param>
    public TenantDomainByDomainSpec(string domain) =>
        _normalized = (domain ?? string.Empty).Trim().ToLowerInvariant();

    /// <summary>
    /// Builds the predicate expression matching non-deleted tenant domains by normalized hostname.
    /// </summary>
    /// <returns>An expression matching <see cref="TenantDomain"/> entities by domain name.</returns>
    public override Expression<Func<TenantDomain, bool>> ToExpression() =>
        d => d.Domain.ToLower() == _normalized && !d.IsDeleted;
}
