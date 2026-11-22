using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Specifications;

// ─── Feature Override Specifications ────────────────────────────

/// <summary>
/// Filters feature overrides by tenant ID.
/// Replaces: .Where(o => o.TenantId == tenantId && !o.IsDeleted)
/// </summary>
public sealed class OverrideByTenantSpec : Specification<TenantFeatureOverride>
{
    private readonly Guid _tenantId;

    public OverrideByTenantSpec(Guid tenantId) => _tenantId = tenantId;

    public override Expression<Func<TenantFeatureOverride, bool>> ToExpression() =>
        o => o.TenantId == _tenantId && !o.IsDeleted;
}

/// <summary>
/// Filters feature overrides by tenant ID and feature ID.
/// Replaces: .Where(o => o.TenantId == tenantId && o.FeatureId == featureId)
/// </summary>
public sealed class OverrideByTenantAndFeatureSpec : Specification<TenantFeatureOverride>
{
    private readonly Guid _tenantId;
    private readonly Guid _featureId;

    public OverrideByTenantAndFeatureSpec(Guid tenantId, Guid featureId)
    {
        _tenantId = tenantId;
        _featureId = featureId;
    }

    public override Expression<Func<TenantFeatureOverride, bool>> ToExpression() =>
        o => o.TenantId == _tenantId && o.FeatureId == _featureId;
}

// ─── Quota Counter Specifications ───────────────────────────────

/// <summary>
/// Filters quota counters by tenant ID and resource type.
/// Replaces: .Where(q => q.TenantId == tenantId && q.ResourceType == resourceType && !q.IsDeleted)
/// </summary>
public sealed class QuotaByTenantAndResourceSpec : Specification<QuotaCounter>
{
    private readonly Guid _tenantId;
    private readonly string _resourceType;

    public QuotaByTenantAndResourceSpec(Guid tenantId, string resourceType)
    {
        _tenantId = tenantId;
        _resourceType = resourceType;
    }

    public override Expression<Func<QuotaCounter, bool>> ToExpression() =>
        q => q.TenantId == _tenantId && q.ResourceType == _resourceType && !q.IsDeleted;
}

/// <summary>
/// Filters quota counters by tenant ID.
/// Replaces: .Where(q => q.TenantId == tenantId && !q.IsDeleted)
/// </summary>
public sealed class QuotaByTenantSpec : Specification<QuotaCounter>
{
    private readonly Guid _tenantId;

    public QuotaByTenantSpec(Guid tenantId) => _tenantId = tenantId;

    public override Expression<Func<QuotaCounter, bool>> ToExpression() =>
        q => q.TenantId == _tenantId && !q.IsDeleted;
}

/// <summary>
/// Filters quota counters by pool root tenant ID and resource type.
/// Replaces: .Where(q => q.PoolRootTenantId == poolRootId && q.ResourceType == resourceType && !q.IsDeleted)
/// </summary>
public sealed class QuotaByPoolRootSpec : Specification<QuotaCounter>
{
    private readonly Guid _poolRootId;
    private readonly string _resourceType;

    public QuotaByPoolRootSpec(Guid poolRootId, string resourceType)
    {
        _poolRootId = poolRootId;
        _resourceType = resourceType;
    }

    public override Expression<Func<QuotaCounter, bool>> ToExpression() =>
        q => q.PoolRootTenantId == _poolRootId && q.ResourceType == _resourceType && !q.IsDeleted;
}

// ─── Edition Promotion Specifications ───────────────────────────

/// <summary>
/// Filters promotions by edition ID.
/// Replaces: .Where(p => p.EditionId == editionId && !p.IsDeleted)
/// </summary>
public sealed class PromotionByEditionSpec : Specification<EditionPromotion>
{
    private readonly Guid _editionId;

    public PromotionByEditionSpec(Guid editionId) => _editionId = editionId;

    public override Expression<Func<EditionPromotion, bool>> ToExpression() =>
        p => p.EditionId == _editionId && !p.IsDeleted;
}

/// <summary>
/// Filters active promotions by promo code for a specific edition.
/// Replaces: .Where(p => p.EditionId == eid && p.PromoCode.ToLower() == code && !p.IsDeleted && p.IsActive)
/// </summary>
public sealed class PromotionByCodeSpec : Specification<EditionPromotion>
{
    private readonly Guid _editionId;
    private readonly string _code;

    public PromotionByCodeSpec(Guid editionId, string promoCode)
    {
        _editionId = editionId;
        _code = promoCode.ToLowerInvariant();
    }

    public override Expression<Func<EditionPromotion, bool>> ToExpression() =>
        p =>
            p.EditionId == _editionId
            && p.PromoCode != null
            && p.PromoCode.Equals(_code, StringComparison.OrdinalIgnoreCase)
            && !p.IsDeleted
            && p.IsActive;
}

// ─── Edition Price Specifications ───────────────────────────────

/// <summary>
/// Filters edition prices by edition ID.
/// Replaces: .Where(p => p.EditionId == editionId && !p.IsDeleted)
/// </summary>
public sealed class EditionPriceByEditionSpec : Specification<EditionPrice>
{
    private readonly Guid _editionId;

    public EditionPriceByEditionSpec(Guid editionId) => _editionId = editionId;

    public override Expression<Func<EditionPrice, bool>> ToExpression() =>
        p => p.EditionId == _editionId && !p.IsDeleted;
}

// ─── Trial Notification Specifications ──────────────────────────

/// <summary>
/// Filters trial notifications by subscription ID and stage.
/// Used by TrialNotificationRepository.ExistsAsync as a dup-send guard before insert.
/// No IsDeleted filter: the DB unique index on (SubscriptionId, Stage)
/// (TrialNotificationConfiguration) has no filter either, so it applies to soft-deleted
/// rows too — matching here avoids a DbUpdateException on insert when a
/// (SubscriptionId, Stage) pair collides with a soft-deleted notification.
/// Replaces: .Where(n => n.SubscriptionId == subId && n.Stage == stage)
/// </summary>
public sealed class TrialNotificationByStageSpec : Specification<TrialNotification>
{
    private readonly Guid _subscriptionId;
    private readonly string _stage;

    public TrialNotificationByStageSpec(Guid subscriptionId, string stage)
    {
        _subscriptionId = subscriptionId;
        _stage = stage;
    }

    public override Expression<Func<TrialNotification, bool>> ToExpression() =>
        n => n.SubscriptionId == _subscriptionId && n.Stage == _stage;
}

/// <summary>
/// Filters trial notifications by subscription ID.
/// Replaces: .Where(n => n.SubscriptionId == subId && !n.IsDeleted)
/// </summary>
public sealed class TrialNotificationBySubscriptionSpec : Specification<TrialNotification>
{
    private readonly Guid _subscriptionId;

    public TrialNotificationBySubscriptionSpec(Guid subscriptionId) =>
        _subscriptionId = subscriptionId;

    public override Expression<Func<TrialNotification, bool>> ToExpression() =>
        n => n.SubscriptionId == _subscriptionId && !n.IsDeleted;
}

// ─── Trial Snapshot Specifications ──────────────────────────────

/// <summary>
/// Filters trial snapshots by subscription ID.
/// Replaces: .Where(s => s.SubscriptionId == subId)
/// </summary>
public sealed class TrialSnapshotBySubscriptionSpec : Specification<TrialSnapshot>
{
    private readonly Guid _subscriptionId;

    public TrialSnapshotBySubscriptionSpec(Guid subscriptionId) => _subscriptionId = subscriptionId;

    public override Expression<Func<TrialSnapshot, bool>> ToExpression() =>
        s => s.SubscriptionId == _subscriptionId;
}
