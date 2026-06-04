using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Specifications;

// ─── External Login Specifications ──────────────────────────────

/// <summary>
/// Filters external logins by provider name and key.
/// Replaces: .Where(e => e.ProviderName == providerName && e.ProviderKey == providerKey)
/// </summary>
public sealed class ExternalLoginByProviderSpec : Specification<ExternalLogin>
{
    private readonly string _providerName;
    private readonly string _providerKey;

    public ExternalLoginByProviderSpec(string providerName, string providerKey)
    {
        _providerName = providerName;
        _providerKey = providerKey;
    }

    public override Expression<Func<ExternalLogin, bool>> ToExpression() =>
        e => e.ProviderName == _providerName && e.ProviderKey == _providerKey;
}

/// <summary>
/// Filters external logins by admin ID.
/// Replaces: .Where(e => e.AdminId == adminId)
/// </summary>
public sealed class ExternalLoginByAdminSpec : Specification<ExternalLogin>
{
    private readonly Guid _adminId;

    public ExternalLoginByAdminSpec(Guid adminId) => _adminId = adminId;

    public override Expression<Func<ExternalLogin, bool>> ToExpression() =>
        e => e.AdminId == _adminId;
}

/// <summary>
/// Filters external logins by user ID.
/// Replaces: .Where(e => e.UserId == userId)
/// </summary>
public sealed class ExternalLoginByUserSpec : Specification<ExternalLogin>
{
    private readonly Guid _userId;

    public ExternalLoginByUserSpec(Guid userId) => _userId = userId;

    public override Expression<Func<ExternalLogin, bool>> ToExpression() =>
        e => e.UserId == _userId;
}

/// <summary>
/// Filters external logins by admin ID and provider name.
/// Replaces: .Where(e => e.AdminId == adminId && e.ProviderName == providerName)
/// </summary>
public sealed class ExternalLoginByAdminAndProviderSpec : Specification<ExternalLogin>
{
    private readonly Guid _adminId;
    private readonly string _providerName;

    public ExternalLoginByAdminAndProviderSpec(Guid adminId, string providerName)
    {
        _adminId = adminId;
        _providerName = providerName;
    }

    public override Expression<Func<ExternalLogin, bool>> ToExpression() =>
        e => e.AdminId == _adminId && e.ProviderName == _providerName;
}
