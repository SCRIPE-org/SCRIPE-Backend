using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Specifications;

// ─── Subscription Scoping ───────────────────────────────────────

/// <summary>
/// Filters subscriptions by tenant ID.
/// Replaces: .Where(s => s.TenantId == tenantId)
/// </summary>
public sealed class SubscriptionByTenantSpec : Specification<TenantSubscription>
{
    private readonly Guid _tenantId;

    public SubscriptionByTenantSpec(Guid tenantId) => _tenantId = tenantId;

    public override Expression<Func<TenantSubscription, bool>> ToExpression() =>
        s => s.TenantId == _tenantId;
}

/// <summary>
/// Filters subscriptions by status.
/// Replaces: .Where(s => s.Status == status)
/// </summary>
public sealed class SubscriptionByStatusSpec : Specification<TenantSubscription>
{
    private readonly SubscriptionStatus _status;

    public SubscriptionByStatusSpec(SubscriptionStatus status) => _status = status;

    public override Expression<Func<TenantSubscription, bool>> ToExpression() =>
        s => s.Status == _status;
}

/// <summary>
/// Filters to active subscriptions only.
/// Replaces: .Where(s => s.Status == SubscriptionStatus.Active)
/// </summary>
public sealed class SubscriptionActiveSpec : Specification<TenantSubscription>
{
    public override Expression<Func<TenantSubscription, bool>> ToExpression() =>
        s => s.Status == SubscriptionStatus.Active;
}

/// <summary>
/// Filters subscriptions by edition ID.
/// Replaces: .Where(s => s.EditionId == editionId)
/// </summary>
public sealed class SubscriptionByEditionSpec : Specification<TenantSubscription>
{
    private readonly Guid _editionId;

    public SubscriptionByEditionSpec(Guid editionId) => _editionId = editionId;

    public override Expression<Func<TenantSubscription, bool>> ToExpression() =>
        s => s.EditionId == _editionId;
}

/// <summary>
/// Filters subscriptions ending before a given date.
/// Useful for trial expiry reconciliation jobs.
/// </summary>
public sealed class SubscriptionExpiringBeforeSpec : Specification<TenantSubscription>
{
    private readonly DateTime _expiryDate;

    public SubscriptionExpiringBeforeSpec(DateTime expiryDate) => _expiryDate = expiryDate;

    public override Expression<Func<TenantSubscription, bool>> ToExpression() =>
        s => s.EndDate != null && s.EndDate <= _expiryDate;
}
