using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Domain.Specifications;

/// <summary>
      /// Search specification for Qualification entities.
      /// Filters by StaffMemberId (case-insensitive contains).
      /// </summary>
public sealed class QualificationSearchSpec : Specification<Qualification>
      {
      private readonly string _search;

      public QualificationSearchSpec(string search) => _search = search.ToLowerInvariant();

      public override Expression<Func<Qualification, bool>> ToExpression() =>
            e => e.Title.ToLower().Contains(_search);
            }