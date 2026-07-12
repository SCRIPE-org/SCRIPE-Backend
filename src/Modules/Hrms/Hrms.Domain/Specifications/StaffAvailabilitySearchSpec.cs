using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Domain.Specifications;

/// <summary>
      /// Search specification for StaffAvailability entities.
      /// Filters by StaffMemberId (case-insensitive contains).
      /// </summary>
public sealed class StaffAvailabilitySearchSpec : Specification<StaffAvailability>
      {
      private readonly string _search;

      public StaffAvailabilitySearchSpec(string search) => _search = search.ToLowerInvariant();

      public override Expression<Func<StaffAvailability, bool>> ToExpression() =>
            e => e.StaffMemberId.ToLower().Contains(_search);
            }