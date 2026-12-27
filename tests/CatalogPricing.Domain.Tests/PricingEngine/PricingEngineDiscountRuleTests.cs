using AstraFlow.Assertions;
using CatalogPricing.Domain.PricingEngine;
using static CatalogPricing.Domain.Tests.PricingEngine.PricingEngineTestFixtures;

namespace CatalogPricing.Domain.Tests.PricingEngine;

/// <summary>
/// Tier 2 (DiscountRule) - applied against whichever base tier 3 (PricingRule) or tier 4
/// (PriceBook) resolves; never against tier 1 (AgreementRate - covered in
/// PricingEngineAgreementRateTests). Covers the StackingPolicy combination rule documented on
/// PricingEngine.StackingPolicy (a work-package judgment call - see that type's doc comment).
/// </summary>
public sealed class PricingEngineDiscountRuleTests
{
    private readonly Guid _offeringId = Guid.NewGuid();
    private readonly Guid _contactId = Guid.NewGuid();

    [Fact]
    public void Evaluate_PercentageDiscount_ReducesPriceBookBase()
    {
        var request = Request(_offeringId, _contactId);
        var books = new[] { PriceBook(_offeringId, 100m) };
        var discounts = new[] { PercentageDiscount(_offeringId, 0.20m) };

        var result = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            NoPricingRules,
            books,
            discounts
        );

        result.Subtotal.Should().Be(100m);
        result.DiscountTotal.Should().Be(20m);
        result.Amount.Should().Be(80m);
    }

    [Fact]
    public void Evaluate_AmountOffDiscount_ReducesBaseByFixedAmount()
    {
        var request = Request(_offeringId, _contactId);
        var books = new[] { PriceBook(_offeringId, 100m) };
        var discounts = new[] { AmountDiscount(_offeringId, 15m) };

        var result = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            NoPricingRules,
            books,
            discounts
        );

        result.DiscountTotal.Should().Be(15m);
        result.Amount.Should().Be(85m);
    }

    [Fact]
    public void Evaluate_Discount_AppliesAgainstPricingRuleBase_NotOnlyPriceBook()
    {
        var request = Request(_offeringId, _contactId);
        var rules = new[] { PricingRule(_offeringId, 50m) };
        var discounts = new[] { PercentageDiscount(_offeringId, 0.10m) };

        var result = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            rules,
            NoPriceBooks,
            discounts
        );

        result.WinningTier.Should().Be(PricingTier.PricingRule);
        result.Subtotal.Should().Be(50m);
        result.DiscountTotal.Should().Be(5m);
        result.Amount.Should().Be(45m);
    }

    [Fact]
    public void Evaluate_ApplicableDiscount_AlwaysBeatsThePlainUndiscountedPriceBookRate()
    {
        // Direct proof of the work-package's documented reading of "promo/discount rule wins
        // over a price-book rule": the discounted result, not the plain book rate, is reported
        // whenever an eligible discount exists.
        var request = Request(_offeringId, _contactId);
        var books = new[] { PriceBook(_offeringId, 100m) };
        var discounts = new[] { PercentageDiscount(_offeringId, 0.10m) };

        var withoutDiscount = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            NoPricingRules,
            books,
            NoDiscounts
        );
        var withDiscount = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            NoPricingRules,
            books,
            discounts
        );

        withoutDiscount.Amount.Should().Be(100m);
        withDiscount.Amount.Should().Be(90m);
        withDiscount.Amount.Should().BeLessThan(withoutDiscount.Amount!.Value);
    }

    [Fact]
    public void Evaluate_AmountOffDiscount_InDifferentCurrency_IsIgnored()
    {
        var request = Request(_offeringId, _contactId, currency: "USD");
        var books = new[] { PriceBook(_offeringId, 100m, currency: "USD") };
        var discounts = new[] { AmountDiscount(_offeringId, 15m, currency: "EUR") };

        var result = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            NoPricingRules,
            books,
            discounts
        );

        result.DiscountTotal.Should().Be(0m);
        result.Amount.Should().Be(100m);
    }

    [Fact]
    public void Evaluate_PercentageDiscount_IsCurrencyAgnostic_AppliesRegardlessOfCurrency()
    {
        var request = Request(_offeringId, _contactId, currency: "EUR");
        var books = new[] { PriceBook(_offeringId, 100m, currency: "EUR") };
        var discounts = new[] { PercentageDiscount(_offeringId, 0.10m) };

        var result = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            NoPricingRules,
            books,
            discounts
        );

        result.DiscountTotal.Should().Be(10m);
    }

    [Fact]
    public void Evaluate_Discount_ConditionsNotMatched_IsIgnored()
    {
        var request = Request(_offeringId, _contactId);
        var books = new[] { PriceBook(_offeringId, 100m) };
        var discounts = new[] { PercentageDiscount(_offeringId, 0.20m, conditionsMatched: false) };

        var result = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            NoPricingRules,
            books,
            discounts
        );

        result.DiscountTotal.Should().Be(0m);
        result.Amount.Should().Be(100m);
    }

    [Fact]
    public void Evaluate_Discount_NotEffective_IsIgnored()
    {
        var request = Request(_offeringId, _contactId, asOfUtc: AsOf);
        var books = new[] { PriceBook(_offeringId, 100m) };
        var discounts = new[]
        {
            PercentageDiscount(_offeringId, 0.20m, effectiveFromUtc: AsOf.AddDays(1)),
        };

        var result = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            NoPricingRules,
            books,
            discounts
        );

        result.DiscountTotal.Should().Be(0m);
    }

    [Fact]
    public void Evaluate_ExclusiveStacking_OnlyHighestPriorityDiscountApplies()
    {
        var request = Request(_offeringId, _contactId);
        var books = new[] { PriceBook(_offeringId, 100m) };
        var winnerId = Guid.NewGuid();
        var loserId = Guid.NewGuid();
        var discounts = new[]
        {
            PercentageDiscount(
                _offeringId,
                0.10m,
                priority: 5,
                stackingPolicy: StackingPolicy.Exclusive,
                id: loserId
            ),
            PercentageDiscount(
                _offeringId,
                0.30m,
                priority: 10,
                stackingPolicy: StackingPolicy.Exclusive,
                id: winnerId
            ),
        };

        var result = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            NoPricingRules,
            books,
            discounts
        );

        result.DiscountTotal.Should().Be(30m);
        result.Amount.Should().Be(70m);
        result.Trace.Single(t => t.CandidateId == winnerId).Applied.Should().BeTrue();
        result.Trace.Single(t => t.CandidateId == loserId).Applied.Should().BeFalse();
    }

    [Fact]
    public void Evaluate_CumulativeStacking_CombinesSequentiallyInPriorityOrder()
    {
        // base 100: first 10% off -> 90, then a flat 5 off -> 85.
        var request = Request(_offeringId, _contactId);
        var books = new[] { PriceBook(_offeringId, 100m) };
        var discounts = new[]
        {
            PercentageDiscount(
                _offeringId,
                0.10m,
                priority: 10,
                stackingPolicy: StackingPolicy.Cumulative
            ),
            AmountDiscount(_offeringId, 5m, priority: 5, stackingPolicy: StackingPolicy.Cumulative),
        };

        var result = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            NoPricingRules,
            books,
            discounts
        );

        result.DiscountTotal.Should().Be(15m);
        result.Amount.Should().Be(85m);
    }

    [Fact]
    public void Evaluate_CumulativeStacking_SkipsAnExclusiveDiscountEncounteredMidStack()
    {
        var request = Request(_offeringId, _contactId);
        var books = new[] { PriceBook(_offeringId, 100m) };
        var skippedId = Guid.NewGuid();
        var discounts = new[]
        {
            PercentageDiscount(
                _offeringId,
                0.10m,
                priority: 10,
                stackingPolicy: StackingPolicy.Cumulative
            ),
            PercentageDiscount(
                _offeringId,
                0.50m,
                priority: 8,
                stackingPolicy: StackingPolicy.Exclusive,
                id: skippedId
            ),
            AmountDiscount(_offeringId, 5m, priority: 5, stackingPolicy: StackingPolicy.Cumulative),
        };

        var result = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            NoPricingRules,
            books,
            discounts
        );

        // 100 -> 10% off -> 90 -> skip the exclusive 50% -> 5 flat off -> 85.
        result.Amount.Should().Be(85m);
        result.Trace.Single(t => t.CandidateId == skippedId).Applied.Should().BeFalse();
    }

    [Fact]
    public void Evaluate_Discount_NeverDrivesPriceBelowZero()
    {
        var request = Request(_offeringId, _contactId);
        var books = new[] { PriceBook(_offeringId, 10m) };
        var discounts = new[] { AmountDiscount(_offeringId, 999m) };

        var result = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            NoPricingRules,
            books,
            discounts
        );

        result.Amount.Should().Be(0m);
        result.DiscountTotal.Should().Be(10m); // clamped: only the actual 10 available was "used"
    }

    [Fact]
    public void Evaluate_StackedDiscounts_NeverDriveTotalPriceBelowZero()
    {
        var request = Request(_offeringId, _contactId);
        var books = new[] { PriceBook(_offeringId, 10m) };
        var discounts = new[]
        {
            AmountDiscount(
                _offeringId,
                8m,
                priority: 10,
                stackingPolicy: StackingPolicy.Cumulative
            ),
            AmountDiscount(_offeringId, 8m, priority: 5, stackingPolicy: StackingPolicy.Cumulative),
        };

        var result = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            NoPricingRules,
            books,
            discounts
        );

        result.Amount.Should().Be(0m);
        result.DiscountTotal.Should().Be(10m);
    }
}
