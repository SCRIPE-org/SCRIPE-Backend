using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="ExternalLogin"/> entities by user ID and provider name.
/// </summary>
public sealed class ExternalLoginByUserAndProviderSpec : Specification<ExternalLogin>
{
    private readonly Guid _userId;
    private readonly string _providerName;

    /// <summary>
    /// Initializes a new instance of <see cref="ExternalLoginByUserAndProviderSpec"/>.
    /// </summary>
    /// <param name="userId">The user identifier to match.</param>
    /// <param name="providerName">The external provider name to match.</param>
    public ExternalLoginByUserAndProviderSpec(Guid userId, string providerName)
    {
        _userId = userId;
        _providerName = providerName;
    }

    /// <summary>
    /// Builds the predicate expression matching external logins by user ID and provider name.
    /// </summary>
    /// <returns>An expression matching <see cref="ExternalLogin"/> entities for the user and provider.</returns>
    public override Expression<Func<ExternalLogin, bool>> ToExpression() =>
        e => e.UserId == _userId && e.ProviderName == _providerName;
}
