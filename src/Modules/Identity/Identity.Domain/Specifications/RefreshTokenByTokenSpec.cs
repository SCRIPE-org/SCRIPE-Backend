using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters <see cref="RefreshToken"/> entities by token string.
/// </summary>
public sealed class RefreshTokenByTokenSpec : Specification<RefreshToken>
{
    private readonly string _token;

    /// <summary>
    /// Initializes a new instance of <see cref="RefreshTokenByTokenSpec"/>.
    /// </summary>
    /// <param name="token">The refresh token string to match.</param>
    public RefreshTokenByTokenSpec(string token) => _token = token;

    /// <summary>
    /// Builds the predicate expression matching refresh tokens by token value.
    /// </summary>
    /// <returns>An expression matching <see cref="RefreshToken"/> entities by token string.</returns>
    public override Expression<Func<RefreshToken, bool>> ToExpression() => rt => rt.Token == _token;
}
