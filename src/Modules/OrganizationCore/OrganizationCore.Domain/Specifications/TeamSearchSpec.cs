using System.Linq.Expressions;
using Core.Domain.Abstractions;
using OrganizationCore.Domain.Entities;

namespace OrganizationCore.Domain.Specifications;

/// <summary>
      /// Search specification for Team entities.
      /// Filters by Name (case-insensitive contains).
      /// </summary>
public sealed class TeamSearchSpec : Specification<Team>
      {
      private readonly string _search;

      public TeamSearchSpec(string search) => _search = search.ToLowerInvariant();

      public override Expression<Func<Team, bool>> ToExpression() =>
            e => e.Name.ToLower().Contains(_search);
            }