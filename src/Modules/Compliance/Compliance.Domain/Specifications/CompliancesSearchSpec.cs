using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Compliance.Domain.Entities;

namespace Compliance.Domain.Specifications;

/// <summary>
      /// Search specification for Compliances entities.
      /// Filters by Name or Description (case-insensitive contains).
      /// </summary>
public sealed class CompliancesSearchSpec : Specification<Compliances>
      {
      private readonly string _search;

      public CompliancesSearchSpec(string search) => _search = search.ToLowerInvariant();

      public override Expression<Func<Compliances, bool>> ToExpression() =>
            e =>
            e.Name.ToLower().Contains(_search)
            || (e.Description != null && e.Description.ToLower().Contains(_search));
            }