using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Searches <see cref="UserGroup"/> entities by localized name (EN/AR), code, or localized description (EN/AR).
/// </summary>
public sealed class UserGroupSearchSpec : Specification<UserGroup>
{
    private readonly string _search;

    /// <summary>
    /// Initializes a new instance of <see cref="UserGroupSearchSpec"/>.
    /// </summary>
    /// <param name="search">The case-normalized search term.</param>
    public UserGroupSearchSpec(string search) => _search = search.ToLowerInvariant();

    /// <summary>
    /// Builds the predicate expression matching user groups against the search term.
    /// </summary>
    /// <returns>An expression matching <see cref="UserGroup"/> entities by name, code, or description.</returns>
    public override Expression<Func<UserGroup, bool>> ToExpression() =>
        g =>
            g.NameEn.Contains(_search)
            || g.NameAr.Contains(_search)
            || g.Code.Contains(_search)
            || (g.DescriptionEn != null && g.DescriptionEn.Contains(_search))
            || (g.DescriptionAr != null && g.DescriptionAr.Contains(_search));
}
