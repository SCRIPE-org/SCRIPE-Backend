using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Searches <see cref="CustomerAccount"/> entities by username, first name, last name, or email without depending on the
/// database's default collation for case-insensitive matching. Optional email aliases support equivalent
/// Unicode and ASCII IDNA domain forms for a complete email query.
/// </summary>
public sealed class CustomerAccountSearchSpec : Specification<CustomerAccount>
{
    private readonly string _search;
    private readonly string? _emailSearchAlias1;
    private readonly string? _emailSearchAlias2;

    /// <summary>
    /// Initializes a new instance of <see cref="CustomerAccountSearchSpec"/>.
    /// </summary>
    /// <param name="search">The case-insensitive search term.</param>
    /// <param name="emailSearchAliases">Optional normalized email aliases (up to two) for IDNA/Unicode matching.</param>
    public CustomerAccountSearchSpec(
        string search,
        IReadOnlyList<string>? emailSearchAliases = null
    )
    {
        _search = search.ToLowerInvariant();
        var aliases =
            emailSearchAliases
                ?.Where(alias => !string.IsNullOrWhiteSpace(alias))
                .Take(2)
                .Select(alias => alias.ToLowerInvariant())
                .ToArray()
            ?? [];
        _emailSearchAlias1 = aliases.ElementAtOrDefault(0);
        _emailSearchAlias2 = aliases.ElementAtOrDefault(1);
    }

    /// <summary>
    /// Builds the predicate expression matching customer accounts against the search term and email aliases.
    /// </summary>
    /// <returns>An expression matching <see cref="CustomerAccount"/> entities by profile fields or email aliases.</returns>
    public override Expression<Func<CustomerAccount, bool>> ToExpression() =>
        u =>
            u.Username.ToLower().Contains(_search)
            || (u.FirstName != null && u.FirstName.ToLower().Contains(_search))
            || (u.LastName != null && u.LastName.ToLower().Contains(_search))
            || (
                u.Email != null
                && (
                    u.Email.ToLower().Contains(_search)
                    || (_emailSearchAlias1 != null && u.Email.ToLower() == _emailSearchAlias1)
                    || (_emailSearchAlias2 != null && u.Email.ToLower() == _emailSearchAlias2)
                )
            );
}
