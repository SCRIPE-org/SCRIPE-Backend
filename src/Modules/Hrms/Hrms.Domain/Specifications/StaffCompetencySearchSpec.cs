using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Domain.Specifications;

/// <summary>
      /// Search specification for StaffCompetency entities.
      /// Filters by StaffMemberId (case-insensitive contains).
      /// </summary>
public sealed class StaffCompetencySearchSpec : Specification<StaffCompetency>
      {
      private readonly string _search;

      public StaffCompetencySearchSpec(string search) => _search = search.ToLowerInvariant();

      public override Expression<Func<StaffCompetency, bool>> ToExpression() =>
            e => e.CompetencyName.ToLower().Contains(_search);
            }