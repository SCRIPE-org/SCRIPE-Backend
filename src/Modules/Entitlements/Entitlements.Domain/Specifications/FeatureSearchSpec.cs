using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Specifications;

/// <summary>
      /// Search specification for Feature entities.
      /// Filters by Name or Description (case-insensitive contains).
      /// </summary>
public sealed class FeatureSearchSpec : Specification<Feature>
      {
      private readonly string _search;

      public FeatureSearchSpec(string search) => _search = search.ToLowerInvariant();

      public override Expression<Func<Feature, bool>> ToExpression() =>
            e =>
            e.Name.ToLower().Contains(_search)
            || (e.Description != null && e.Description.ToLower().Contains(_search));
            }