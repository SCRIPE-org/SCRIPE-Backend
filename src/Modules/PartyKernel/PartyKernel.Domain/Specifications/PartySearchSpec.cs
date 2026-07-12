using System.Linq.Expressions;
using Core.Domain.Abstractions;
using PartyKernel.Domain.Entities;

namespace PartyKernel.Domain.Specifications;

/// <summary>
      /// Search specification for Party entities.
      /// Filters by DisplayName (case-insensitive contains).
      /// </summary>
public sealed class PartySearchSpec : Specification<Party>
      {
      private readonly string _search;

      public PartySearchSpec(string search) => _search = search.ToLowerInvariant();

      public override Expression<Func<Party, bool>> ToExpression() =>
            e => e.DisplayName.ToLower().Contains(_search);
            }