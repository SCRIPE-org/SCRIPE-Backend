using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters active (non-revoked, non-expired) <see cref="RefreshToken"/> entities by customer account ID.
/// </summary>
public sealed class RefreshTokenActiveByCustomerAccountSpec : Specification<RefreshToken>
{
    private readonly Guid _customerAccountId;

    /// <summary>
    /// Initializes a new instance of <see cref="RefreshTokenActiveByCustomerAccountSpec"/>.
    /// </summary>
    /// <param name="customerAccountId">The customer account identifier to match.</param>
    public RefreshTokenActiveByCustomerAccountSpec(Guid customerAccountId) =>
        _customerAccountId = customerAccountId;

    /// <summary>
    /// Builds the predicate expression matching active, non-expired refresh tokens for the customer account.
    /// </summary>
    /// <returns>An expression matching active <see cref="RefreshToken"/> entities by customer account ID.</returns>
    public override Expression<Func<RefreshToken, bool>> ToExpression() =>
        rt =>
            rt.CustomerAccountId == _customerAccountId
            && rt.RevokedAt == null
            && rt.ExpiresAt > DateTime.UtcNow
            && (!rt.AbsoluteExpiresAt.HasValue || rt.AbsoluteExpiresAt.Value > DateTime.UtcNow);
}
