using AstraFlow.Assertions;
using CatalogPricing.Domain.PricingEngine;
using static CatalogPricing.Domain.Tests.PricingEngine.PricingEngineTestFixtures;

namespace CatalogPricing.Domain.Tests.PricingEngine;

/// <summary>
/// Tier 4 (PriceBook) - the offering's plain default entry, used only when no agreement rate and
/// no pricing rule applies (Architecture Map §8: "Default offering price").
/// </summary>
public sealed class PricingEnginePriceBookTests
{
    private readonly Guid _offeringId = Guid.NewGuid();
    private readonly Guid _contactId = Guid.NewGuid();

    [Fact]
    public void Evaluate_PriceBook_WinsWhenNoAgreementOrRuleApplies()
    {
        var request = Request(_offeringId, _contactId);
        var bookId = Guid.NewGuid();
        var books = new[] { PriceBook(_offeringId, 60m, id: bookId) };

        var result = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            NoPricingRules,
            books,
            NoDiscounts
        );

        result.IsPriced.Should().BeTrue();
        result.WinningTier.Should().Be(PricingTier.PriceBook);
        result.WinningCandidateId.Should().Be(bookId);
        result.Amount.Should().Be(60m);
    }

    [Fact]
    public void Evaluate_MultiplePriceBooks_HighestPriorityWins()
    {
        var request = Request(_offeringId, _contactId);
        var specificId = Guid.NewGuid();
        var books = new[]
        {
            PriceBook(_offeringId, 50m, priority: 0),
            PriceBook(_offeringId, 65m, priority: 10, id: specificId),
        };

        var result = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            NoPricingRules,
            books,
            NoDiscounts
        );

        result.WinningCandidateId.Should().Be(specificId);
        result.Amount.Should().Be(65m);
    }

    [Fact]
    public void Evaluate_PriceBook_ForDifferentOffering_IsIgnored_ResultsInUnpriceable()
    {
        var request = Request(_offeringId, _contactId);
        var books = new[] { PriceBook(Guid.NewGuid(), 60m) };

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
    public void Evaluate_PriceBook_InDifferentCurrency_IsIgnored()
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
    public void Evaluate_PriceBook_NotEffective_IsIgnored()
    {
        var request = Request(_offeringId, _contactId, asOfUtc: AsOf);
        var books = new[] { PriceBook(_offeringId, 60m, effectiveFromUtc: AsOf.AddDays(1)) };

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
    public void Evaluate_PriceBook_MultipliesUnitPriceByQuantity()
    {
        var request = Request(_offeringId, _contactId, quantity: 4);
        var books = new[] { PriceBook(_offeringId, 12.5m) };

        var result = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            NoPricingRules,
            books,
            NoDiscounts
        );

        result.Subtotal.Should().Be(50m);
        result.Amount.Should().Be(50m);
    }
}
