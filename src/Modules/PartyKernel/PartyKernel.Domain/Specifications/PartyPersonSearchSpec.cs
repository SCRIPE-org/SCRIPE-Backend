using System.Linq.Expressions;
using Core.Domain.Abstractions;
using PartyKernel.Domain.Entities;

namespace PartyKernel.Domain.Specifications;

/// <summary>
/// Search specification for PartyPerson entities.
/// Filters by canonical full name and the retained legacy name columns.
/// </summary>
public sealed class PartyPersonSearchSpec : Specification<PartyPerson>
{
    private readonly string _search;

    public PartyPersonSearchSpec(string search) => _search = search.ToLowerInvariant();

    public override Expression<Func<PartyPerson, bool>> ToExpression() =>
        e =>
            (e.FullName ?? string.Empty).ToLower().Contains(_search)
            || (e.FirstName ?? string.Empty).ToLower().Contains(_search)
            || (e.LastName ?? string.Empty).ToLower().Contains(_search);
}
