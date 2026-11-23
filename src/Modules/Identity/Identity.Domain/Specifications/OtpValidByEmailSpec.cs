using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters valid (non-used, non-expired) <see cref="OtpCode"/> entities by email and purpose.
/// </summary>
public sealed class OtpValidByEmailSpec : Specification<OtpCode>
{
    private readonly string _email;
    private readonly int _purpose;

    /// <summary>
    /// Initializes a new instance of <see cref="OtpValidByEmailSpec"/>.
    /// </summary>
    /// <param name="email">The target email address.</param>
    /// <param name="purpose">The numeric OTP purpose code.</param>
    public OtpValidByEmailSpec(string email, int purpose)
    {
        _email = email.Trim().ToLowerInvariant();
        _purpose = purpose;
    }

    /// <summary>
    /// Builds the predicate expression matching active, unexpired OTP codes for the email and purpose.
    /// </summary>
    /// <returns>An expression matching valid <see cref="OtpCode"/> entities.</returns>
    public override Expression<Func<OtpCode, bool>> ToExpression() =>
        o =>
            o.Email.ToLower() == _email
            && o.Purpose == _purpose
            && !o.IsUsed
            && o.ExpiresAt > DateTime.UtcNow;
}
