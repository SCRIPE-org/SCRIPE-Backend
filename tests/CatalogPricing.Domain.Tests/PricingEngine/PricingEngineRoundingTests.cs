using AstraFlow.Assertions;
using CatalogPricing.Domain.PricingEngine;
using static CatalogPricing.Domain.Tests.PricingEngine.PricingEngineTestFixtures;

namespace CatalogPricing.Domain.Tests.PricingEngine;

/// <summary>
/// Currency and rounding determinism - Slice C exit gate: "decimal + explicit ISO currency,
/// deterministic rounding". Locks in round-half-away-from-zero at the currency's ISO 4217
/// minor-unit precision (see CurrencyPrecision's doc comment for the citation and the
/// work-package judgment call: the Wave 2B docs require determinism but never name a midpoint
/// mode, so this follows the repository's own existing, twice-repeated
/// MidpointRounding.AwayFromZero convention rather than introducing banker's rounding as a second,
/// inconsistent rule).
/// </summary>
public sealed class PricingEngineRoundingTests
{
    private readonly Guid _offeringId = Guid.NewGuid();
    private readonly Guid _contactId = Guid.NewGuid();

    [Fact]
    public void Evaluate_TwoDecimalCurrency_ExactMidpoint_RoundsAwayFromZero()
    {
        var request = Request(_offeringId, _contactId, currency: "USD");
        var books = new[] { PriceBook(_offeringId, 10.005m, currency: "USD") };

        var result = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            NoPricingRules,
            books,
            NoDiscounts
        );

        result.Amount.Should().Be(10.01m); // NOT 10.00m, which banker's/ToEven rounding would give.
    }

    [Fact]
    public void Evaluate_ZeroDecimalCurrency_RoundsToWholeUnits_AwayFromZero()
    {
        var request = Request(_offeringId, _contactId, currency: "JPY");
        var books = new[] { PriceBook(_offeringId, 1500.5m, currency: "JPY") };

        var result = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            NoPricingRules,
            books,
            NoDiscounts
        );

        result.Amount.Should().Be(1501m);
    }

    [Fact]
    public void Evaluate_ThreeDecimalCurrency_RoundsToThreeDecimals_AwayFromZero()
    {
        var request = Request(_offeringId, _contactId, currency: "KWD");
        var books = new[] { PriceBook(_offeringId, 10.1235m, currency: "KWD") };

        var result = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            NoPricingRules,
            books,
            NoDiscounts
        );

        result.Amount.Should().Be(10.124m);
    }

    [Fact]
    public void Evaluate_RoundingAdjustment_ReflectsTheExactDeltaRoundingIntroduced()
    {
        var request = Request(_offeringId, _contactId, currency: "USD");
        var books = new[] { PriceBook(_offeringId, 10.005m, currency: "USD") };

        var result = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            NoPricingRules,
            books,
            NoDiscounts
        );

        result.RoundingAdjustment.Should().Be(0.005m);
    }

    [Fact]
    public void Evaluate_SameBoundaryInput_AlwaysProducesTheSameRoundedAmount()
    {
        var request = Request(_offeringId, _contactId, currency: "USD");
        var books = new[] { PriceBook(_offeringId, 33.335m, currency: "USD") };

        var first = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            NoPricingRules,
            books,
            NoDiscounts
        );
        var second = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            NoPricingRules,
            books,
            NoDiscounts
        );

        first.Amount.Should().Be(second.Amount);
        first.Amount.Should().Be(33.34m);
    }

    [Fact]
    public void Evaluate_RoundingIsAppliedOnlyOnce_NotToEachDiscountStep()
    {
        // If rounding were (incorrectly) applied after each discount step, 100 - 33.335 would
        // round to 66.67 (an exact midpoint, away-from-zero) before the second discount ever saw
        // it, and the final result would be 66.67. Because this engine rounds only the final
        // amount, the second discount operates on the exact unrounded 66.665, giving 66.66.
        var request = Request(_offeringId, _contactId, currency: "USD");
        var books = new[] { PriceBook(_offeringId, 100m, currency: "USD") };
        var discounts = new[]
        {
            AmountDiscount(
                _offeringId,
                33.335m,
                priority: 10,
                stackingPolicy: StackingPolicy.Cumulative
            ),
            AmountDiscount(
                _offeringId,
                0.005m,
                priority: 5,
                stackingPolicy: StackingPolicy.Cumulative
            ),
        };

        var result = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            NoPricingRules,
            books,
            discounts
        );

        result.Amount.Should().Be(66.66m);
    }
}
