using System.Linq.Expressions;
using Core.Domain.Abstractions;
using ResourceSchedulingBooking.Domain.Entities;

namespace ResourceSchedulingBooking.Domain.Specifications;

/// <summary>
      /// Search specification for SchedulableResource entities.
      /// Filters by Name or Description (case-insensitive contains).
      /// </summary>
public sealed class SchedulableResourceSearchSpec : Specification<SchedulableResource>
      {
      private readonly string _search;

      public SchedulableResourceSearchSpec(string search) => _search = search.ToLowerInvariant();

      public override Expression<Func<SchedulableResource, bool>> ToExpression() =>
            e =>
            e.Name.ToLower().Contains(_search)
            || (e.Description != null && e.Description.ToLower().Contains(_search));
            }