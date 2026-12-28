using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters unused <see cref="OtpCode"/> entities by customer account ID.
/// </summary>
public sealed class OtpUnusedByCustomerAccountSpec : Specification<OtpCode>
{
    private readonly Guid _customerAccountId;

    /// <summary>
    /// Initializes a new instance of <see cref="OtpUnusedByCustomerAccountSpec"/>.
    /// </summary>
    /// <param name="customerAccountId">The customer account identifier to match.</param>
    public OtpUnusedByCustomerAccountSpec(Guid customerAccountId) =>
        _customerAccountId = customerAccountId;

    /// <summary>
    /// Builds the predicate expression matching unused OTP codes for the specified customer account.
    /// </summary>
    /// <returns>An expression matching unused <see cref="OtpCode"/> entities by customer account ID.</returns>
    public override Expression<Func<OtpCode, bool>> ToExpression() =>
        o => o.CustomerAccountId == _customerAccountId && !o.IsUsed;
}
