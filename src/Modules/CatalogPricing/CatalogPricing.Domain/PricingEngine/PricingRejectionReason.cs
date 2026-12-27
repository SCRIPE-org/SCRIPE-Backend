namespace CatalogPricing.Domain.PricingEngine;

/// <summary>
/// Why a <see cref="PricingRequest"/> could not be priced. Architecture Map §8, precedence step 6:
/// "Reject as unpriceable — NEVER silently use zero." This is deliberately a single, coarse-grained
/// value — the granular "why" (which candidates existed, which were rejected and for what specific
/// reason: offering mismatch, currency mismatch, expired, conditions not matched) lives in
/// <see cref="PriceCalculation.Trace"/>, exactly as <c>ConflictReasonCode</c> names the failing
/// *dimension* while <c>ConflictEvaluation.Explanation</c>/numeric fields carry the specifics.
///
/// Explicit integer value per architecture rule BE-026, matching <c>ConflictReasonCode</c>.
/// </summary>
public enum PricingRejectionReason
{
    /// <summary>No active agreement rate, no condition-eligible pricing rule, and no price-book
    /// default entry resolved to a price for this offering/contact/currency/instant. See
    /// <see cref="PriceCalculation.Trace"/> for the per-candidate reasons.</summary>
    NoApplicablePriceSource = 0,
}
