namespace Entitlements.Application.Abstractions;

/// <summary>
/// Syncs promotions for Stripe-enabled self-service editions to Stripe Coupons
/// and Promotion Codes. Implemented in Infrastructure (StripeCatalogSyncService).
///
/// Sync eligibility rules (R12):
///   - Edition must have IsSelfServiceEnabled = true
///   - Edition must NOT be contact-sales-only
///   - Promotion.ApplicableCycle must be null (cycle-locked promos are not representable in Stripe v1)
///   - FixedAmount promotions must have a resolvable currency (DiscountCurrency set)
///   - Free / Ultimate tier editions are not synced (NotSyncable)
///
/// On a successful sync:
///   - Promotion.StripeCouponId is set (created once, reused on re-runs)
///   - Promotion.StripePromotionCodeId is set if PromoCode is non-null
///   - Promotion.SyncStatus = Synced, LastSyncedAt = UtcNow
///
/// On failure:
///   - Promotion.SyncStatus = Failed, SyncError = exception message
///   - An OperationalAlert of type "PromoSyncFailed" is created
/// </summary>
public interface IStripeCatalogSyncService
{
    /// <summary>
    /// Sync a single promotion to Stripe. Idempotent — safe to call repeatedly.
    /// Creates the Stripe Coupon if it does not exist, updates metadata if it does.
    /// Creates a Stripe Promotion Code if PromoCode is non-null and not yet created.
    /// </summary>
    /// <param name="promotionId">ID of the EditionPromotion to sync.</param>
    /// <param name="ct">Cancellation token.</param>
    Task SyncPromotionAsync(Guid promotionId, CancellationToken ct = default);

    /// <summary>
    /// Sync all Pending or Failed promotions for all active self-service editions.
    /// Called nightly by PromoReconcileJob (02:30 UTC).
    /// Returns the number of promotions successfully synced in this run.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    Task<int> ReconcileAllAsync(CancellationToken ct = default);

    /// <summary>
    /// Archive a Stripe Coupon when a promotion is deactivated or deleted.
    /// Stripe does not allow deleting coupons with redemptions — archives instead.
    /// No-op if StripeCouponId is null or the coupon is already archived.
    /// </summary>
    /// <param name="promotionId">ID of the EditionPromotion to archive in Stripe.</param>
    /// <param name="ct">Cancellation token.</param>
    Task ArchivePromotionAsync(Guid promotionId, CancellationToken ct = default);
}
