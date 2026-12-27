using AstraFlow.Assertions;
using CatalogPricing.Domain.PricingEngine;
using static CatalogPricing.Domain.Tests.PricingEngine.PricingEngineTestFixtures;

namespace CatalogPricing.Domain.Tests.PricingEngine;

/// <summary>
/// The unpriceable-rejection path (Architecture Map §8, precedence step 6: "Reject as unpriceable
/// - NEVER silently use zero"). Required exit-gate test for Slice C - treated as non-negotiable
/// per the work-package brief.
/// </summary>
public sealed class PricingEngineUnpriceableTests
{
    private readonly Guid _offeringId = Guid.NewGuid();
    private readonly Guid _contactId = Guid.NewGuid();

    [Fact]
    public void Evaluate_NoCandidatesAtAll_ReturnsUnpriceable_NeverZero()
    {
        var request = Request(_offeringId, _contactId);

        var result = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            NoPricingRules,
            NoPriceBooks,
            NoDiscounts
        );

        result.IsPriced.Should().BeFalse();
        result.Amount.Should().BeNull();
        result.CurrencyCode.Should().BeNull();
        result.Subtotal.Should().BeNull();
        result.WinningTier.Should().BeNull();
        result.WinningCandidateId.Should().BeNull();
        result.RejectionReason.Should().Be(PricingRejectionReason.NoApplicablePriceSource);
    }

    [Fact]
    public void Evaluate_OnlyMismatchedOfferingCandidates_ReturnsUnpriceable()
    {
        var request = Request(_offeringId, _contactId);
        var otherOffering = Guid.NewGuid();
        var agreements = new[] { AgreementRate(otherOffering, _contactId, 80m) };
        var rules = new[] { PricingRule(otherOffering, 45m) };
        var books = new[] { PriceBook(otherOffering, 60m) };

        var result = PricingEvaluator.Evaluate(request, agreements, rules, books, NoDiscounts);

        result.IsPriced.Should().BeFalse();
    }

    [Fact]
    public void Evaluate_OnlyExpiredCandidates_ReturnsUnpriceable()
    {
        var request = Request(_offeringId, _contactId, asOfUtc: AsOf);
        var books = new[]
        {
            PriceBook(
                _offeringId,
                60m,
                effectiveFromUtc: FarPast,
                effectiveToUtc: AsOf.AddYears(-1)
            ),
        };

        var result = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            NoPricingRules,
            books,
            NoDiscounts
        );

        result.IsPriced.Should().BeFalse();
    }

    [Fact]
    public void Evaluate_OnlyMismatchedCurrencyCandidates_ReturnsUnpriceable()
    {
        var request = Request(_offeringId, _contactId, currency: "USD");
        var books = new[] { PriceBook(_offeringId, 60m, currency: "EUR") };

        var result = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            NoPricingRules,
            books,
            NoDiscounts
        );

        result.IsPriced.Should().BeFalse();
    }

    [Fact]
    public void Evaluate_Unpriceable_TraceStillExplainsEveryCandidate()
    {
        var request = Request(_offeringId, _contactId);
        var otherOffering = Guid.NewGuid();
        var bookId = Guid.NewGuid();
        var books = new[] { PriceBook(otherOffering, 60m, id: bookId) };

        var result = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            NoPricingRules,
            books,
            NoDiscounts
        );

        result.Trace.Should().NotBeEmpty();
        var entry = result.Trace.Single(t => t.CandidateId == bookId);
        entry.Applied.Should().BeFalse();
        entry.Reason.Should().Contain("Offering mismatch");
    }

    [Fact]
    public void Evaluate_Unpriceable_DiscountsAreMarkedNotApplicable()
    {
        var request = Request(_offeringId, _contactId);
        var discountId = Guid.NewGuid();
        var discounts = new[] { PercentageDiscount(_offeringId, 0.10m, id: discountId) };

        var result = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            NoPricingRules,
            NoPriceBooks,
            discounts
        );

        result.IsPriced.Should().BeFalse();
        result.Trace.Single(t => t.CandidateId == discountId).Applied.Should().BeFalse();
    }
}
