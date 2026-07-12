using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Hrms.Domain.Entities;

namespace Hrms.Domain.Specifications;

/// <summary>
      /// Search specification for Certification entities.
      /// Filters by StaffMemberId (case-insensitive contains).
      /// </summary>
public sealed class CertificationSearchSpec : Specification<Certification>
      {
      private readonly string _search;

      public CertificationSearchSpec(string search) => _search = search.ToLowerInvariant();

      public override Expression<Func<Certification, bool>> ToExpression() =>
            e => e.Name.ToLower().Contains(_search);
            }