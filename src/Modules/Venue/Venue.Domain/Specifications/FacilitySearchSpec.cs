using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Venue.Domain.Entities;

namespace Venue.Domain.Specifications;

/// <summary>Search specification for Facility entities. Filters by Code, Name, or Description.</summary>
/// <summary>
/// Represents the FacilitySearchSpec type.
/// </summary>
public sealed class FacilitySearchSpec : Specification<Facility>
{
    private readonly string _search;

    public FacilitySearchSpec(string search) => _search = search.ToLowerInvariant();

    public override Expression<Func<Facility, bool>> ToExpression() =>
        e =>
            e.Code.ToLower().Contains(_search)
            || e.Name.ToLower().Contains(_search)
            || (e.Description != null && e.Description.ToLower().Contains(_search));
}
