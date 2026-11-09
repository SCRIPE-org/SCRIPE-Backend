using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

// ─── OTP Code Specifications ────────────────────────────────────

/// <summary>
/// Filters valid (non-used, non-expired) OTP codes by email and purpose.
/// Replaces: .Where(o => o.Email == email && o.Purpose == purpose && !o.IsUsed && o.ExpiresAt > now)
/// </summary>
public sealed class OtpValidByEmailSpec : Specification<OtpCode>
{
    private readonly string _email;
    private readonly int _purpose;

    public OtpValidByEmailSpec(string email, int purpose)
    {
        _email = email;
        _purpose = purpose;
    }

    public override Expression<Func<OtpCode, bool>> ToExpression() =>
        o =>
            o.Email == _email
            && o.Purpose == _purpose
            && !o.IsUsed
            && o.ExpiresAt > DateTime.UtcNow;
}

/// <summary>
/// Filters unused OTP codes by email and purpose (for invalidation).
/// Replaces: .Where(o => o.Email == email && o.Purpose == purpose && !o.IsUsed)
/// </summary>
public sealed class OtpUnusedByEmailSpec : Specification<OtpCode>
{
    private readonly string _email;
    private readonly int _purpose;

    public OtpUnusedByEmailSpec(string email, int purpose)
    {
        _email = email;
        _purpose = purpose;
    }

    public override Expression<Func<OtpCode, bool>> ToExpression() =>
        o => o.Email == _email && o.Purpose == _purpose && !o.IsUsed;
}

/// <summary>
/// Filters unused OTP codes by user ID.
/// Replaces: .Where(o => o.UserId == userId && !o.IsUsed)
/// </summary>
public sealed class OtpUnusedByUserSpec : Specification<OtpCode>
{
    private readonly Guid _userId;

    public OtpUnusedByUserSpec(Guid userId) => _userId = userId;

    public override Expression<Func<OtpCode, bool>> ToExpression() =>
        o => o.UserId == _userId && !o.IsUsed;
}

/// <summary>
/// Filters unused OTP codes by admin ID.
/// Replaces: .Where(o => o.AdminId == adminId && !o.IsUsed)
/// </summary>
public sealed class OtpUnusedByAdminSpec : Specification<OtpCode>
{
    private readonly Guid _adminId;

    public OtpUnusedByAdminSpec(Guid adminId) => _adminId = adminId;

    public override Expression<Func<OtpCode, bool>> ToExpression() =>
        o => o.AdminId == _adminId && !o.IsUsed;
}

/// <summary>
/// Filters expired OTP codes before a cutoff.
/// Replaces: .Where(o => o.ExpiresAt < cutoff)
/// </summary>
public sealed class OtpExpiredBeforeSpec : Specification<OtpCode>
{
    private readonly DateTime _cutoff;

    public OtpExpiredBeforeSpec(DateTime cutoff) => _cutoff = cutoff;

    public override Expression<Func<OtpCode, bool>> ToExpression() => o => o.ExpiresAt < _cutoff;
}
