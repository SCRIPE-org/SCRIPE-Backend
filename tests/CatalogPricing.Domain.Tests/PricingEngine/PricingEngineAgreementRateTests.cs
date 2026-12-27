using AstraFlow.Assertions;
using CatalogPricing.Domain.PricingEngine;
using static CatalogPricing.Domain.Tests.PricingEngine.PricingEngineTestFixtures;

namespace CatalogPricing.Domain.Tests.PricingEngine;

/// <summary>
/// Tier 1 (AgreementRate) precedence - Architecture Map §8, precedence steps 1-2, collapsed into
/// one tier here (see PricingEvaluator's doc comment for why). An active agreement rate must win
/// over every lower tier and skip discounting entirely.
/// </summary>
public sealed class PricingEngineAgreementRateTests
{
    private readonly Guid _offeringId = Guid.NewGuid();
    private readonly Guid _contactId = Guid.NewGuid();

    [Fact]
    public void Evaluate_AgreementRate_WinsOverPricingRuleAndPriceBookAndDiscount()
    {
        var request = Request(_offeringId, _contactId);
        var agreementRateId = Guid.NewGuid();
        var agreements = new[] { AgreementRate(_offeringId, _contactId, 80m, id: agreementRateId) };
        var rules = new[] { PricingRule(_offeringId, 70m) };
        var books = new[] { PriceBook(_offeringId, 60m) };
        var discounts = new[] { PercentageDiscount(_offeringId, 0.50m) };

        var result = PricingEvaluator.Evaluate(request, agreements, rules, books, discounts);

        result.IsPriced.Should().BeTrue();
        result.WinningTier.Should().Be(PricingTier.AgreementRate);
        result.WinningCandidateId.Should().Be(agreementRateId);
        result.Amount.Should().Be(80m);
        result.Subtotal.Should().Be(80m);
        result.DiscountTotal.Should().Be(0m);
    }

    [Fact]
    public void Evaluate_AgreementRate_ForDifferentContact_IsIgnored_FallsThroughToPriceBook()
    {
        var request = Request(_offeringId, _contactId);
        var agreements = new[] { AgreementRate(_offeringId, Guid.NewGuid(), 80m) };
        var books = new[] { PriceBook(_offeringId, 60m) };

        var result = PricingEvaluator.Evaluate(
            request,
            agreements,
            NoPricingRules,
            books,
            NoDiscounts
        );

        result.WinningTier.Should().Be(PricingTier.PriceBook);
        result.Amount.Should().Be(60m);
    }

    [Fact]
    public void Evaluate_AgreementRate_ForDifferentOffering_IsIgnored()
    {
        var request = Request(_offeringId, _contactId);
        var agreements = new[] { AgreementRate(Guid.NewGuid(), _contactId, 80m) };
        var books = new[] { PriceBook(_offeringId, 60m) };

        var result = PricingEvaluator.Evaluate(
            request,
            agreements,
            NoPricingRules,
            books,
            NoDiscounts
        );

        result.WinningTier.Should().Be(PricingTier.PriceBook);
    }

    [Fact]
    public void Evaluate_AgreementRate_InDifferentCurrency_IsIgnored()
    {
        var request = Request(_offeringId, _contactId, currency: "USD");
        var agreements = new[] { AgreementRate(_offeringId, _contactId, 80m, currency: "EUR") };
        var books = new[] { PriceBook(_offeringId, 60m, currency: "USD") };

        var result = PricingEvaluator.Evaluate(
            request,
            agreements,
            NoPricingRules,
            books,
            NoDiscounts
        );

        result.WinningTier.Should().Be(PricingTier.PriceBook);
    }

    [Fact]
    public void Evaluate_AgreementRate_NotYetEffective_IsIgnored()
    {
        var request = Request(_offeringId, _contactId, asOfUtc: AsOf);
        var agreements = new[]
        {
            AgreementRate(_offeringId, _contactId, 80m, effectiveFromUtc: AsOf.AddDays(1)),
        };
        var books = new[] { PriceBook(_offeringId, 60m) };

        var result = PricingEvaluator.Evaluate(
            request,
            agreements,
            NoPricingRules,
            books,
            NoDiscounts
        );

        result.WinningTier.Should().Be(PricingTier.PriceBook);
    }

    [Fact]
    public void Evaluate_AgreementRate_Expired_IsIgnored()
    {
        var request = Request(_offeringId, _contactId, asOfUtc: AsOf);
        var agreements = new[]
        {
            AgreementRate(
                _offeringId,
                _contactId,
                80m,
                effectiveFromUtc: FarPast,
                effectiveToUtc: AsOf.AddDays(-1)
            ),
        };
        var books = new[] { PriceBook(_offeringId, 60m) };

        var result = PricingEvaluator.Evaluate(
            request,
            agreements,
            NoPricingRules,
            books,
            NoDiscounts
        );

        result.WinningTier.Should().Be(PricingTier.PriceBook);
    }

    [Fact]
    public void Evaluate_AgreementRate_ExactlyAtEffectiveToBoundary_IsExpired()
    {
        // Half-open [from, to): AsOfUtc == EffectiveToUtc means the rate is no longer effective.
        var request = Request(_offeringId, _contactId, asOfUtc: AsOf);
        var agreements = new[]
        {
            AgreementRate(
                _offeringId,
                _contactId,
                80m,
                effectiveFromUtc: FarPast,
                effectiveToUtc: AsOf
            ),
        };
        var books = new[] { PriceBook(_offeringId, 60m) };

        var result = PricingEvaluator.Evaluate(
            request,
            agreements,
            NoPricingRules,
            books,
            NoDiscounts
        );

        result.WinningTier.Should().Be(PricingTier.PriceBook);
    }

    [Fact]
    public void Evaluate_MultipleEligibleAgreementRates_MostRecentlyEffectiveWins()
    {
        var request = Request(_offeringId, _contactId, asOfUtc: AsOf);
        var olderId = Guid.NewGuid();
        var newerId = Guid.NewGuid();
        var agreements = new[]
        {
            AgreementRate(
                _offeringId,
                _contactId,
                80m,
                effectiveFromUtc: AsOf.AddYears(-2),
                id: olderId
            ),
            AgreementRate(
                _offeringId,
                _contactId,
                95m,
                effectiveFromUtc: AsOf.AddYears(-1),
                id: newerId
            ),
        };

        var result = PricingEvaluator.Evaluate(
            request,
            agreements,
            NoPricingRules,
            NoPriceBooks,
            NoDiscounts
        );

        result.WinningCandidateId.Should().Be(newerId);
        result.Amount.Should().Be(95m);
    }

    [Fact]
    public void Evaluate_AgreementRate_MultipliesUnitPriceByQuantity()
    {
        var request = Request(_offeringId, _contactId, quantity: 3);
        var agreements = new[] { AgreementRate(_offeringId, _contactId, 25m) };

        var result = PricingEvaluator.Evaluate(
            request,
            agreements,
            NoPricingRules,
            NoPriceBooks,
            NoDiscounts
        );

        result.Subtotal.Should().Be(75m);
        result.Amount.Should().Be(75m);
    }

    [Fact]
    public void Evaluate_AgreementRate_Trace_RecordsDiscountsAsNotApplied()
    {
        var request = Request(_offeringId, _contactId);
        var agreementRateId = Guid.NewGuid();
        var discountId = Guid.NewGuid();
        var agreements = new[] { AgreementRate(_offeringId, _contactId, 80m, id: agreementRateId) };
        var discounts = new[] { PercentageDiscount(_offeringId, 0.50m, id: discountId) };

        var result = PricingEvaluator.Evaluate(
            request,
            agreements,
            NoPricingRules,
            NoPriceBooks,
            discounts
        );

        var discountEntry = result.Trace.Single(t => t.CandidateId == discountId);
        discountEntry.Applied.Should().BeFalse();
        discountEntry.Tier.Should().Be(PricingTier.DiscountRule);
        discountEntry.Reason.Should().Contain(agreementRateId.ToString());
    }
}
