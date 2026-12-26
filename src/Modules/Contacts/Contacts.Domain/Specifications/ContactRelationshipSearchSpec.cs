using System.Linq.Expressions;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Core.Domain.Abstractions;

namespace Contacts.Domain.Specifications;

/// <summary>
/// Search specification for ContactRelationship entities.
/// ContactRelationship is a link entity with no free-text field; its meaningful search
/// dimension is the relationship type. The term is matched against
/// <see cref="ContactRelationshipType"/> names (case-insensitive contains) and resolved to
/// matching enum values, which EF Core translates to a provider-neutral
/// <c>RelationshipType IN (...)</c> predicate. An unmatched term yields no results.
/// </summary>
public sealed class ContactRelationshipSearchSpec : Specification<ContactRelationship>
{
    private readonly List<ContactRelationshipType> _matchedTypes;

    public ContactRelationshipSearchSpec(string search)
    {
        var term = (search ?? string.Empty).Trim().ToLowerInvariant();
        _matchedTypes = Enum.GetValues<ContactRelationshipType>()
            .Where(t => t.ToString().ToLowerInvariant().Contains(term))
            .ToList();
    }

    public override Expression<Func<ContactRelationship, bool>> ToExpression() =>
        e => _matchedTypes.Contains(e.RelationshipType);
}
