using System.Linq.Expressions;
using Core.Domain.Abstractions;
using PartyKernel.Domain.Entities;

namespace PartyKernel.Domain.Specifications;

/// <summary>
      /// Search specification for PartyOrganization entities.
      /// Filters by LegalName (case-insensitive contains).
      /// </summary>
public sealed class PartyOrganizationSearchSpec : Specification<PartyOrganization>
      {
      private readonly string _search;

      public PartyOrganizationSearchSpec(string search) => _search = search.ToLowerInvariant();

      public override Expression<Func<PartyOrganization, bool>> ToExpression() =>
            e => e.LegalName.ToLower().Contains(_search);
            }