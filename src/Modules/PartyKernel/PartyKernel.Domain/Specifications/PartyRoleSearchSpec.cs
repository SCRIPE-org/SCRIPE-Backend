using System.Linq.Expressions;
using Core.Domain.Abstractions;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;

namespace PartyKernel.Domain.Specifications;

/// <summary>
/// Search specification for PartyRole entities.
/// PartyRole is a link entity with no free-text field; its meaningful search dimension
/// is the role type. The term is matched against <see cref="PartyRoleType"/> names
/// (case-insensitive contains) and resolved to matching enum values, which EF Core
/// translates to a provider-neutral <c>RoleType IN (...)</c> predicate.
/// An unmatched term yields no results.
/// </summary>
public sealed class PartyRoleSearchSpec : Specification<PartyRole>
{
    private readonly List<PartyRoleType> _matchedTypes;

    public PartyRoleSearchSpec(string search)
    {
        var term = (search ?? string.Empty).Trim().ToLowerInvariant();
        _matchedTypes = Enum.GetValues<PartyRoleType>()
            .Where(t => t.ToString().ToLowerInvariant().Contains(term))
            .ToList();
    }

    public override Expression<Func<PartyRole, bool>> ToExpression() =>
        e => _matchedTypes.Contains(e.RoleType);
}
