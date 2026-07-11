using System.Linq.Expressions;
using Core.Domain.Abstractions;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Domain.Specifications;

/// <summary>
      /// Search specification for BusinessUnit entities.
      /// Filters by Name (case-insensitive contains).
      /// </summary>
public sealed class BusinessUnitSearchSpec : Specification<BusinessUnit>
      {
      private readonly string _search;

      public BusinessUnitSearchSpec(string search) => _search = search.ToLowerInvariant();

      public override Expression<Func<BusinessUnit, bool>> ToExpression() =>
            e => e.Name.ToLower().Contains(_search);
            }