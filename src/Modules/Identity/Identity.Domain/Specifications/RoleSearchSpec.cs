using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Searches <see cref="Role"/> entities by localized name (EN/AR), code, or localized description (EN/AR)
/// without depending on the database's default collation for case-insensitive matching.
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
            (r.NameEn != null && r.NameEn.ToLower().Contains(_search))
            || (r.NameAr != null && r.NameAr.ToLower().Contains(_search))
            || (r.Code != null && r.Code.ToLower().Contains(_search))
            || (r.DescriptionEn != null && r.DescriptionEn.ToLower().Contains(_search))
            || (r.DescriptionAr != null && r.DescriptionAr.ToLower().Contains(_search));
}
