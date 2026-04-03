using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

// ─── Refresh Token Specifications ───────────────────────────────

/// <summary>
/// Filters refresh tokens by token string.
/// Replaces: .Where(rt => rt.Token == token)
/// </summary>
public sealed class RefreshTokenByTokenSpec : Specification<RefreshToken>
{
    private readonly string _token;

    public RefreshTokenByTokenSpec(string token) => _token = token;

    public override Expression<Func<RefreshToken, bool>> ToExpression() =>
        rt => rt.Token == _token;
}

/// <summary>
/// Filters active (non-revoked, non-expired) refresh tokens by admin ID.
/// Replaces: .Where(rt => rt.AdminId == adminId && rt.RevokedAt == null && rt.ExpiresAt > now)
/// </summary>
public sealed class RefreshTokenActiveByAdminSpec : Specification<RefreshToken>
{
    private readonly Guid _adminId;

    public RefreshTokenActiveByAdminSpec(Guid adminId) => _adminId = adminId;

    public override Expression<Func<RefreshToken, bool>> ToExpression() =>
        rt => rt.AdminId == _adminId && rt.RevokedAt == null && rt.ExpiresAt > DateTime.UtcNow;
}

/// <summary>
/// Filters non-revoked refresh tokens by admin ID.
/// Replaces: .Where(rt => rt.AdminId == adminId && rt.RevokedAt == null)
/// </summary>
public sealed class RefreshTokenNonRevokedByAdminSpec : Specification<RefreshToken>
{
    private readonly Guid _adminId;

    public RefreshTokenNonRevokedByAdminSpec(Guid adminId) => _adminId = adminId;

    public override Expression<Func<RefreshToken, bool>> ToExpression() =>
        rt => rt.AdminId == _adminId && rt.RevokedAt == null;
}

/// <summary>
/// Filters non-revoked refresh tokens by user ID.
/// Replaces: .Where(rt => rt.UserId == userId && rt.RevokedAt == null)
/// </summary>
public sealed class RefreshTokenNonRevokedByUserSpec : Specification<RefreshToken>
{
    private readonly Guid _userId;

    public RefreshTokenNonRevokedByUserSpec(Guid userId) => _userId = userId;

    public override Expression<Func<RefreshToken, bool>> ToExpression() =>
        rt => rt.UserId == _userId && rt.RevokedAt == null;
}

/// <summary>
/// Filters expired refresh tokens before a cutoff date.
/// Replaces: .Where(rt => rt.ExpiresAt < cutoff)
/// </summary>
public sealed class RefreshTokenExpiredBeforeSpec : Specification<RefreshToken>
{
    private readonly DateTime _cutoff;

    public RefreshTokenExpiredBeforeSpec(DateTime cutoff) => _cutoff = cutoff;

    public override Expression<Func<RefreshToken, bool>> ToExpression() =>
        rt => rt.ExpiresAt < _cutoff;
}
