using System.Linq.Expressions;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Core.Domain.Abstractions;

namespace Contacts.Domain.Specifications;

/// <summary>
/// Search specification for ContactRole entities.
/// ContactRole is a link entity with no free-text field; its meaningful search dimension
/// is the role type. The term is matched against <see cref="ContactRoleType"/> names
/// (case-insensitive contains) and resolved to matching enum values, which EF Core
/// translates to a provider-neutral <c>RoleType IN (...)</c> predicate.
/// An unmatched term yields no results.
/// </summary>
public sealed class ContactRoleSearchSpec : Specification<ContactRole>
{
    private readonly List<ContactRoleType> _matchedTypes;

    public ContactRoleSearchSpec(string search)
    {
        var term = (search ?? string.Empty).Trim().ToLowerInvariant();
        _matchedTypes = Enum.GetValues<ContactRoleType>()
            .Where(t => t.ToString().ToLowerInvariant().Contains(term))
            .ToList();
    }

    public override Expression<Func<ContactRole, bool>> ToExpression() =>
        e => _matchedTypes.Contains(e.RoleType);
}
