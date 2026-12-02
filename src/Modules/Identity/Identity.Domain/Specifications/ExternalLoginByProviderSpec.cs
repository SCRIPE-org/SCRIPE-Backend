using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="ExternalLogin"/> entities by external provider name and provider key.
/// </summary>
public sealed class ExternalLoginByProviderSpec : Specification<ExternalLogin>
{
    private readonly string _providerName;
    private readonly string _providerKey;

    /// <summary>
    /// Initializes a new instance of <see cref="ExternalLoginByProviderSpec"/>.
    /// </summary>
    /// <param name="providerName">The external authentication provider name.</param>
    /// <param name="providerKey">The unique subject key issued by the external provider.</param>
    public ExternalLoginByProviderSpec(string providerName, string providerKey)
    {
        _providerName = providerName;
        _providerKey = providerKey;
    }

    /// <summary>
    /// Builds the predicate expression matching external logins by provider name and key.
    /// </summary>
    /// <returns>An expression matching <see cref="ExternalLogin"/> entities for the provider key pair.</returns>
    public override Expression<Func<ExternalLogin, bool>> ToExpression() =>
        e => e.ProviderName == _providerName && e.ProviderKey == _providerKey;
}
