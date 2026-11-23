using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

/// <summary>
/// Filters active (non-revoked, non-expired) <see cref="RefreshToken"/> entities by admin ID.
/// </summary>
public sealed class RefreshTokenActiveByAdminSpec : Specification<RefreshToken>
{
    private readonly Guid _adminId;

    /// <summary>
    /// Initializes a new instance of <see cref="RefreshTokenActiveByAdminSpec"/>.
    /// </summary>
    /// <param name="adminId">The admin identifier to match.</param>
    public RefreshTokenActiveByAdminSpec(Guid adminId) => _adminId = adminId;

    /// <summary>
    /// Builds the predicate expression matching active, non-expired refresh tokens for the admin.
    /// </summary>
    /// <returns>An expression matching active <see cref="RefreshToken"/> entities by admin ID.</returns>
    public override Expression<Func<RefreshToken, bool>> ToExpression() =>
        rt =>
            rt.AdminId == _adminId
            && rt.RevokedAt == null
            && rt.ExpiresAt > DateTime.UtcNow
            && (!rt.AbsoluteExpiresAt.HasValue || rt.AbsoluteExpiresAt.Value > DateTime.UtcNow);
}
