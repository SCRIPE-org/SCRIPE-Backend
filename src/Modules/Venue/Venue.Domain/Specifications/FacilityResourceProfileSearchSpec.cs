using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Venue.Domain.Entities;

namespace Venue.Domain.Specifications;

/// <summary>Search specification for FacilityResourceProfile entities. Filters by Code, Name, or Description.</summary>
public sealed class FacilityResourceProfileSearchSpec : Specification<FacilityResourceProfile>
{
    private readonly string _search;

    /// <summary>
    /// Initializes a search specification matching <see cref="FacilityResourceProfile"/> records.
    /// </summary>
    /// <param name="search">Case-insensitive search term matched against code, name, or description.</param>
    public FacilityResourceProfileSearchSpec(string search) => _search = search.ToLowerInvariant();

    /// <summary>
    /// Builds the predicate expression filtering profiles by code, name, or description.
    /// </summary>
    /// <returns>A LINQ predicate expression for <see cref="FacilityResourceProfile"/>.</returns>
    public override Expression<Func<FacilityResourceProfile, bool>> ToExpression() =>
        e =>
            e.Code.ToLower().Contains(_search)
            || e.Name.ToLower().Contains(_search)
            || (e.Description != null && e.Description.ToLower().Contains(_search));
}
