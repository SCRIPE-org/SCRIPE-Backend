using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters expired <see cref="RefreshToken"/> entities whose expiration is before a cutoff timestamp.
/// </summary>
public sealed class RefreshTokenExpiredBeforeSpec : Specification<RefreshToken>
{
    private readonly DateTime _cutoff;

    /// <summary>
    /// Initializes a new instance of <see cref="RefreshTokenExpiredBeforeSpec"/>.
    /// </summary>
    /// <param name="cutoff">The UTC cutoff timestamp.</param>
    public RefreshTokenExpiredBeforeSpec(DateTime cutoff) => _cutoff = cutoff;

    /// <summary>
    /// Builds the predicate expression matching refresh tokens expired prior to the cutoff timestamp.
    /// </summary>
    /// <returns>An expression matching expired <see cref="RefreshToken"/> entities.</returns>
    public override Expression<Func<RefreshToken, bool>> ToExpression() =>
        rt => rt.ExpiresAt < _cutoff;
}
