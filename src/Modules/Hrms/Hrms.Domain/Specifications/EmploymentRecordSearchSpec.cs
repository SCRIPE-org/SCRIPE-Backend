using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Domain.Specifications;

/// <summary>
      /// Search specification for EmploymentRecord entities.
      /// Filters by StaffMemberId (case-insensitive contains).
      /// </summary>
public sealed class EmploymentRecordSearchSpec : Specification<EmploymentRecord>
      {
      private readonly string _search;

      public EmploymentRecordSearchSpec(string search) => _search = search.ToLowerInvariant();

      public override Expression<Func<EmploymentRecord, bool>> ToExpression() =>
            e => e.EmploymentType.ToLower().Contains(_search);
            }