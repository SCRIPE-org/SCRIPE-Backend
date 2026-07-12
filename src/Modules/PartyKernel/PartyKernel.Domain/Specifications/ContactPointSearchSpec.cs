using System.Linq.Expressions;
using Core.Domain.Abstractions;
using PartyKernel.Domain.Entities;

namespace PartyKernel.Domain.Specifications;

/// <summary>
      /// Search specification for ContactPoint entities.
      /// Filters by Value (case-insensitive contains).
      /// </summary>
public sealed class ContactPointSearchSpec : Specification<ContactPoint>
      {
      private readonly string _search;

      public ContactPointSearchSpec(string search) => _search = search.ToLowerInvariant();

      public override Expression<Func<ContactPoint, bool>> ToExpression() =>
            e => e.Value.ToLower().Contains(_search);
            }