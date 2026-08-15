namespace CatalogPricing.Domain.PricingEngine;

/// <summary>
/// How a <see cref="CandidateDiscountRule"/> combines with other applicable discounts on the same
/// request. Architecture Map §4.3 names a <c>StackingPolicy</c> field on the real
/// <c>PricingRule</c>/<c>DiscountRule</c> entities but does not enumerate its values or combination
/// semantics anywhere in the required reading (Architecture Map §8, Implementation Master Plan §5
/// Slice C, Test/Security/Migration Matrix) — this two-value shape and the sequential-compounding
/// combination rule in <see cref="PricingEvaluator"/> are a work-package judgment call, disclosed
/// in the work-package report alongside the rounding-mode call.
///
/// Explicit integer values per architecture rule BE-026, matching <c>ConflictReasonCode</c>.
/// </summary>
public enum StackingPolicy
{
    /// <summary>This discount does not combine with any other discount. When the
    /// highest-priority eligible discount is <see cref="Exclusive"/>, it alone applies and every
    /// other eligible discount is rejected with a "superseded by an exclusive higher-priority
    /// discount" trace reason. When an <see cref="Exclusive"/> discount is *not* the
    /// highest-priority eligible one, it is simply not applied — it never joins a cumulative
    /// stack started by a higher-priority discount either.</summary>
    Exclusive = 0,

    /// <summary>This discount combines with other <see cref="Cumulative"/> discounts. Starting
    /// from the highest-priority eligible discount, every subsequent eligible discount that is
    /// also <see cref="Cumulative"/> is applied in descending-priority order, each one computed
    /// against the running amount left after the discounts applied before it (sequential
    /// compounding, never re-based on the original subtotal). An <see cref="Exclusive"/> discount
    /// encountered while walking the stack is skipped, not inserted into the chain.</summary>
    Cumulative = 1,
}
