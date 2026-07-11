using System.Linq.Expressions;
using Core.Domain.Abstractions;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Domain.Specifications;

/// <summary>
      /// Search specification for LegalEntity entities.
      /// Filters by Name (case-insensitive contains).
      /// </summary>
public sealed class LegalEntitySearchSpec : Specification<LegalEntity>
      {
      private readonly string _search;

      public LegalEntitySearchSpec(string search) => _search = search.ToLowerInvariant();

      public override Expression<Func<LegalEntity, bool>> ToExpression() =>
            e => e.Name.ToLower().Contains(_search);
            }