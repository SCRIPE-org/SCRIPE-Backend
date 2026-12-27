using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="ExternalLogin"/> entities by user ID.
/// </summary>
public sealed class ExternalLoginByCustomerAccountSpec : Specification<ExternalLogin>
{
    private readonly Guid _customerAccountId;

    /// <summary>
    /// Initializes a new instance of <see cref="ExternalLoginByCustomerAccountSpec"/>.
    /// </summary>
    /// <param name="customerAccountId">The user identifier to match.</param>
    public ExternalLoginByCustomerAccountSpec(Guid customerAccountId) => _customerAccountId = customerAccountId;

    /// <summary>
    /// Builds the predicate expression matching external logins linked to the specified user.
    /// </summary>
    /// <returns>An expression matching <see cref="ExternalLogin"/> entities by user ID.</returns>
    public override Expression<Func<ExternalLogin, bool>> ToExpression() =>
        e => e.CustomerAccountId == _customerAccountId;
}
