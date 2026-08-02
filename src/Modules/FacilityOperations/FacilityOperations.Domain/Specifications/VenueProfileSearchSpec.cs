using System.Linq.Expressions;
using Core.Domain.Abstractions;
using FacilityOperations.Domain.Entities;

namespace FacilityOperations.Domain.Specifications;

/// <summary>
      /// Search specification for VenueProfile entities.
      /// Filters by Name or Description (case-insensitive contains).
      /// </summary>
public sealed class VenueProfileSearchSpec : Specification<VenueProfile>
      {
      private readonly string _search;

      public VenueProfileSearchSpec(string search) => _search = search.ToLowerInvariant();

      public override Expression<Func<VenueProfile, bool>> ToExpression() =>
            e =>
            e.Name.ToLower().Contains(_search)
            || (e.Description != null && e.Description.ToLower().Contains(_search));
            }