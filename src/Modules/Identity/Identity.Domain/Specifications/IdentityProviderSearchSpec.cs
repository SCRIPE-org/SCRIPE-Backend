using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Searches <see cref="IdentityProvider"/> entities by name, protocol, or button label.
/// </summary>
public sealed class IdentityProviderSearchSpec : Specification<IdentityProvider>
{
    private readonly string _search;

    /// <summary>
    /// Initializes a new instance of <see cref="IdentityProviderSearchSpec"/>.
    /// </summary>
    /// <param name="search">The case-normalized search term.</param>
    public IdentityProviderSearchSpec(string search) => _search = search.ToLowerInvariant();

    /// <summary>
    /// Builds the predicate expression matching identity providers by name, protocol, or button label.
    /// </summary>
    /// <returns>An expression matching <see cref="IdentityProvider"/> entities against the search term.</returns>
    public override Expression<Func<IdentityProvider, bool>> ToExpression() =>
        p =>
            p.Name.Contains(_search)
            || p.Protocol.Contains(_search)
            || (p.ButtonLabel != null && p.ButtonLabel.Contains(_search));
}
