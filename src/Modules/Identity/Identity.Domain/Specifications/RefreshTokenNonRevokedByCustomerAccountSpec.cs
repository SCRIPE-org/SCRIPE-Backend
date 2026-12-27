using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters non-revoked <see cref="RefreshToken"/> entities by customer account ID.
/// </summary>
public sealed class RefreshTokenNonRevokedByCustomerAccountSpec : Specification<RefreshToken>
{
    private readonly Guid _customerAccountId;

    /// <summary>
    /// Initializes a new instance of <see cref="RefreshTokenNonRevokedByCustomerAccountSpec"/>.
    /// </summary>
    /// <param name="customerAccountId">The customer account identifier to match.</param>
    public RefreshTokenNonRevokedByCustomerAccountSpec(Guid customerAccountId) =>
        _customerAccountId = customerAccountId;

    /// <summary>
    /// Builds the predicate expression matching non-revoked refresh tokens for the specified customer account.
    /// </summary>
    /// <returns>An expression matching non-revoked <see cref="RefreshToken"/> entities by customer account ID.</returns>
    public override Expression<Func<RefreshToken, bool>> ToExpression() =>
        rt => rt.CustomerAccountId == _customerAccountId && rt.RevokedAt == null;
}
