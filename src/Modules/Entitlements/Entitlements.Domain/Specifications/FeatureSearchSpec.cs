using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Specifications;

/// <summary>
/// Search specification for Feature entities.
/// Filters by Name or Description (case-insensitive contains).
/// Note: EF Core translates .Contains() to LIKE which is case-insensitive on
/// SQL Server (CI collation) and PostgreSQL (EF converts to ILIKE).
/// </summary>
public sealed class FeatureSearchSpec : Specification<Feature>
{
    private readonly string _search;

    public FeatureSearchSpec(string search) => _search = search;

    public override Expression<Func<Feature, bool>> ToExpression() =>
          e =>
          e.Name.Contains(_search)
          || (e.Description != null && e.Description.Contains(_search));
}