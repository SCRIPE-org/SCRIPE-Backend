using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Searches <see cref="OAuthApplication"/> entities by display name, client ID, or description.
/// </summary>
public sealed class OAuthAppSearchSpec : Specification<OAuthApplication>
{
    private readonly string _search;

    /// <summary>
    /// Initializes a new instance of <see cref="OAuthAppSearchSpec"/>.
    /// </summary>
    /// <param name="search">The case-normalized search term.</param>
    public OAuthAppSearchSpec(string search) => _search = search.ToLowerInvariant();

    /// <summary>
    /// Builds the predicate expression matching OAuth applications against the search term.
    /// </summary>
    /// <returns>An expression matching <see cref="OAuthApplication"/> entities by display name, client ID, or description.</returns>
    public override Expression<Func<OAuthApplication, bool>> ToExpression() =>
        a =>
            a.DisplayName.Contains(_search)
            || a.ClientId.Contains(_search)
            || (a.Description != null && a.Description.Contains(_search));
}
