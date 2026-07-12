using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Domain.Specifications;

/// <summary>
      /// Search specification for StaffAssignment entities.
      /// Filters by StaffMemberId (case-insensitive contains).
      /// </summary>
public sealed class StaffAssignmentSearchSpec : Specification<StaffAssignment>
      {
      private readonly string _search;

      public StaffAssignmentSearchSpec(string search) => _search = search.ToLowerInvariant();

      public override Expression<Func<StaffAssignment, bool>> ToExpression() =>
            e => e.AssignmentType.ToLower().Contains(_search);
            }