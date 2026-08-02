using System.Linq.Expressions;
using Core.Domain.Abstractions;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;

namespace PartyKernel.Domain.Specifications;

/// <summary>
/// Search specification for PartyRelationship entities.
/// PartyRelationship is a link entity with no free-text field; its meaningful search
/// dimension is the relationship type. The term is matched against
/// <see cref="PartyRelationshipType"/> names (case-insensitive contains) and resolved to
/// matching enum values, which EF Core translates to a provider-neutral
/// <c>RelationshipType IN (...)</c> predicate. An unmatched term yields no results.
/// </summary>
public sealed class PartyRelationshipSearchSpec : Specification<PartyRelationship>
{
    private readonly List<PartyRelationshipType> _matchedTypes;

    public PartyRelationshipSearchSpec(string search)
    {
        var term = (search ?? string.Empty).Trim().ToLowerInvariant();
        _matchedTypes = Enum.GetValues<PartyRelationshipType>()
            .Where(t => t.ToString().ToLowerInvariant().Contains(term))
            .ToList();
    }

    public override Expression<Func<PartyRelationship, bool>> ToExpression() =>
        e => _matchedTypes.Contains(e.RelationshipType);
}
