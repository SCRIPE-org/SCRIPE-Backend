using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters non-revoked <see cref="RefreshToken"/> entities by admin ID.
/// </summary>
public sealed class RefreshTokenNonRevokedByAdminSpec : Specification<RefreshToken>
{
    private readonly Guid _adminId;

    /// <summary>
    /// Initializes a new instance of <see cref="RefreshTokenNonRevokedByAdminSpec"/>.
    /// </summary>
    /// <param name="adminId">The admin identifier to match.</param>
    public RefreshTokenNonRevokedByAdminSpec(Guid adminId) => _adminId = adminId;

    /// <summary>
    /// Builds the predicate expression matching non-revoked refresh tokens for the specified admin.
    /// </summary>
    /// <returns>An expression matching non-revoked <see cref="RefreshToken"/> entities by admin ID.</returns>
    public override Expression<Func<RefreshToken, bool>> ToExpression() =>
        rt => rt.AdminId == _adminId && rt.RevokedAt == null;
}
