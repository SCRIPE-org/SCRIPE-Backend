using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Contacts.Domain.Entities;

namespace Contacts.Domain.Specifications;

/// <summary>
/// Search specification for Contact entities.
/// Filters by DisplayName (case-insensitive contains).
/// </summary>
public sealed class ContactSearchSpec : Specification<Contact>
{
    private readonly string _search;

    public ContactSearchSpec(string search) => _search = search.ToLowerInvariant();

    public override Expression<Func<Contact, bool>> ToExpression() =>
        e => e.DisplayName.ToLower().Contains(_search);
}
