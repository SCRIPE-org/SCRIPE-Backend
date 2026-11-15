using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Searches <see cref="Role"/> entities by localized name (EN/AR), code, or English description.
/// </summary>
public sealed class RoleSearchSpec : Specification<Role>
{
    private readonly string _search;

    /// <summary>
    /// Initializes a new instance of <see cref="RoleSearchSpec"/>.
    /// </summary>
    /// <param name="search">The case-normalized search term.</param>
    public RoleSearchSpec(string search) => _search = search.ToLowerInvariant();

    /// <summary>
    /// Builds the predicate expression matching roles against the search term.
    /// </summary>
    /// <returns>An expression matching <see cref="Role"/> entities by name, code, or description.</returns>
    public override Expression<Func<Role, bool>> ToExpression() =>
        r =>
            r.NameEn.Contains(_search)
            || r.NameAr.Contains(_search)
            || r.Code.Contains(_search)
            || (r.DescriptionEn != null && r.DescriptionEn.Contains(_search));
}
