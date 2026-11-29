using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Venue.Domain.Entities;

namespace Venue.Domain.Specifications;

/// <summary>
/// Search specification for SchedulableResource entities.
/// Filters by Name or Description (case-insensitive contains).
/// </summary>
public sealed class SchedulableResourceSearchSpec : Specification<SchedulableResource>
{
    private readonly string _search;

    /// <summary>
    /// Initializes a search specification matching <see cref="SchedulableResource"/> records.
    /// </summary>
    /// <param name="search">Case-insensitive search term matched against name or description.</param>
    public SchedulableResourceSearchSpec(string search) => _search = search.ToLowerInvariant();

    /// <summary>
    /// Builds the predicate expression filtering schedulable resources by name or description.
    /// </summary>
    /// <returns>A LINQ predicate expression for <see cref="SchedulableResource"/>.</returns>
    public override Expression<Func<SchedulableResource, bool>> ToExpression() =>
        e =>
            e.Name.ToLower().Contains(_search)
            || (e.Description != null && e.Description.ToLower().Contains(_search));
}
