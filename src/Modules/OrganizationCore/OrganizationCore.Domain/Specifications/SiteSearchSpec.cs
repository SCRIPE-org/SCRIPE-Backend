using System.Linq.Expressions;
using Core.Domain.Abstractions;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Domain.Specifications;

/// <summary>
      /// Search specification for Site entities.
      /// Filters by Name (case-insensitive contains).
      /// </summary>
public sealed class SiteSearchSpec : Specification<Site>
      {
      private readonly string _search;

      public SiteSearchSpec(string search) => _search = search.ToLowerInvariant();

      public override Expression<Func<Site, bool>> ToExpression() =>
            e => e.Name.ToLower().Contains(_search);
            }