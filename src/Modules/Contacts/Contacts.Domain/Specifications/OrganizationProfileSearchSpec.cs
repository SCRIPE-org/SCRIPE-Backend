using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Contacts.Domain.Entities;

namespace Contacts.Domain.Specifications;

/// <summary>
/// Search specification for OrganizationProfile entities.
/// Filters by LegalName (case-insensitive contains).
/// </summary>
public sealed class OrganizationProfileSearchSpec : Specification<OrganizationProfile>
{
    private readonly string _search;

    public OrganizationProfileSearchSpec(string search) => _search = search.ToLowerInvariant();

    public override Expression<Func<OrganizationProfile, bool>> ToExpression() =>
        e => e.LegalName.ToLower().Contains(_search);
}
