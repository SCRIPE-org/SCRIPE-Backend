using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters expired <see cref="OtpCode"/> entities whose expiration is before a cutoff timestamp.
/// </summary>
public sealed class OtpExpiredBeforeSpec : Specification<OtpCode>
{
    private readonly DateTime _cutoff;

    /// <summary>
    /// Initializes a new instance of <see cref="OtpExpiredBeforeSpec"/>.
    /// </summary>
    /// <param name="cutoff">The UTC cutoff timestamp.</param>
    public OtpExpiredBeforeSpec(DateTime cutoff) => _cutoff = cutoff;

    /// <summary>
    /// Builds the predicate expression matching OTP codes expired prior to the cutoff timestamp.
    /// </summary>
    /// <returns>An expression matching expired <see cref="OtpCode"/> entities.</returns>
    public override Expression<Func<OtpCode, bool>> ToExpression() => o => o.ExpiresAt < _cutoff;
}
