using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Media.Domain.Entities;

namespace Media.Domain.Specifications;

/// <summary>
      /// Search specification for Medias entities.
      /// Filters by Name or Description (case-insensitive contains).
      /// </summary>
public sealed class MediasSearchSpec : Specification<Medias>
      {
      private readonly string _search;

      public MediasSearchSpec(string search) => _search = search.ToLowerInvariant();

      public override Expression<Func<Medias, bool>> ToExpression() =>
            e =>
            e.Name.ToLower().Contains(_search)
            || (e.Description != null && e.Description.ToLower().Contains(_search));
            }