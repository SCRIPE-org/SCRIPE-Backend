using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Integrations.Domain.Entities;

namespace Integrations.Domain.Specifications;

/// <summary>
      /// Search specification for Integration entities.
      /// Filters by Name or Description (case-insensitive contains).
      /// </summary>
public sealed class IntegrationSearchSpec : Specification<Integration>
      {
      private readonly string _search;

      public IntegrationSearchSpec(string search) => _search = search.ToLowerInvariant();

      public override Expression<Func<Integration, bool>> ToExpression() =>
            e =>
            e.Name.ToLower().Contains(_search)
            || (e.Description != null && e.Description.ToLower().Contains(_search));
            }