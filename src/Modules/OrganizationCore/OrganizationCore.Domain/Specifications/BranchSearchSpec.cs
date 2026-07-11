using System.Linq.Expressions;
using Core.Domain.Abstractions;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Domain.Specifications;

/// <summary>
      /// Search specification for Branch entities.
      /// Filters by Name (case-insensitive contains).
      /// </summary>
public sealed class BranchSearchSpec : Specification<Branch>
      {
      private readonly string _search;

      public BranchSearchSpec(string search) => _search = search.ToLowerInvariant();

      public override Expression<Func<Branch, bool>> ToExpression() =>
            e => e.Name.ToLower().Contains(_search);
            }