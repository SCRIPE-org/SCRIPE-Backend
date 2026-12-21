using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters unused <see cref="OtpCode"/> entities by user ID.
/// </summary>
public sealed class OtpUnusedByCustomerAccountSpec : Specification<OtpCode>
{
    private readonly Guid _userId;

    /// <summary>
    /// Initializes a new instance of <see cref="OtpUnusedByCustomerAccountSpec"/>.
    /// </summary>
    /// <param name="userId">The user identifier to match.</param>
    public OtpUnusedByCustomerAccountSpec(Guid userId) => _userId = userId;

    /// <summary>
    /// Builds the predicate expression matching unused OTP codes for the specified user.
    /// </summary>
    /// <returns>An expression matching unused <see cref="OtpCode"/> entities by user ID.</returns>
    public override Expression<Func<OtpCode, bool>> ToExpression() =>
        o => o.CustomerAccountId == _userId && !o.IsUsed;
}
