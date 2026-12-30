using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Contacts.Domain.Entities;

namespace Contacts.Domain.Specifications;

/// <summary>
/// Search specification for PersonProfile entities.
/// Filters by canonical full name and the retained legacy name columns.
/// </summary>
public sealed class PersonProfileSearchSpec : Specification<PersonProfile>
{
    private readonly string _search;

    public PersonProfileSearchSpec(string search) => _search = search.ToLowerInvariant();

    public override Expression<Func<PersonProfile, bool>> ToExpression() =>
        e =>
            (e.FullName ?? string.Empty).ToLower().Contains(_search)
            || (e.FirstName ?? string.Empty).ToLower().Contains(_search)
            || (e.LastName ?? string.Empty).ToLower().Contains(_search);
}
