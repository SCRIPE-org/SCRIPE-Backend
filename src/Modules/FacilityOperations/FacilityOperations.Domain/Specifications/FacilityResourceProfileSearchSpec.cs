using System.Linq.Expressions;
using Core.Domain.Abstractions;
using FacilityOperations.Domain.Entities;

namespace FacilityOperations.Domain.Specifications;

/// <summary>Search specification for FacilityResourceProfile entities. Filters by Code, Name, or Description.</summary>
public sealed class FacilityResourceProfileSearchSpec : Specification<FacilityResourceProfile>
{
    private readonly string _search;

    public FacilityResourceProfileSearchSpec(string search) => _search = search.ToLowerInvariant();

    public override Expression<Func<FacilityResourceProfile, bool>> ToExpression() =>
        e =>
            e.Code.ToLower().Contains(_search)
            || e.Name.ToLower().Contains(_search)
            || (e.Description != null && e.Description.ToLower().Contains(_search));
}
