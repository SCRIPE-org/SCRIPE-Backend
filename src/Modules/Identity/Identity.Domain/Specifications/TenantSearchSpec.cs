using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Searches <see cref="Tenant"/> entities by name, code, or description.
/// </summary>
public sealed class TenantSearchSpec : Specification<Tenant>
{
    private readonly string _search;

    /// <summary>
    /// Initializes a new instance of <see cref="TenantSearchSpec"/>.
    /// </summary>
    /// <param name="search">The case-normalized search term.</param>
    public TenantSearchSpec(string search) => _search = search.ToLowerInvariant();

    /// <summary>
    /// Builds the predicate expression matching tenants against the search term.
    /// </summary>
    /// <returns>An expression matching <see cref="Tenant"/> entities by name, code, or description.</returns>
    public override Expression<Func<Tenant, bool>> ToExpression() =>
        t =>
            t.Name.Contains(_search)
            || t.Code.Contains(_search)
            || (t.Description != null && t.Description.Contains(_search));
}
