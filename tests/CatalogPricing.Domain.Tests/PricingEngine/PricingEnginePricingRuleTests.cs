using AstraFlow.Assertions;
using CatalogPricing.Domain.PricingEngine;
using static CatalogPricing.Domain.Tests.PricingEngine.PricingEngineTestFixtures;

namespace CatalogPricing.Domain.Tests.PricingEngine;

/// <summary>
/// Tier 3 (PricingRule) precedence - wins over Tier 4 (PriceBook) when no agreement rate applies
/// (Architecture Map §8: "Site/resource price book rule" wins over "Default offering price").
/// </summary>
public sealed class PricingEnginePricingRuleTests
{
    private readonly Guid _offeringId = Guid.NewGuid();
    private readonly Guid _contactId = Guid.NewGuid();

    [Fact]
    public void Evaluate_PricingRule_WinsOverPriceBook()
    {
        var request = Request(_offeringId, _contactId);
        var ruleId = Guid.NewGuid();
        var rules = new[] { PricingRule(_offeringId, 45m, id: ruleId) };
        var books = new[] { PriceBook(_offeringId, 60m) };

        var result = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            rules,
            books,
            NoDiscounts
        );

        result.WinningTier.Should().Be(PricingTier.PricingRule);
        result.WinningCandidateId.Should().Be(ruleId);
        result.Amount.Should().Be(45m);
    }

    [Fact]
    public void Evaluate_MultiplePricingRules_HighestPriorityWins()
    {
        var request = Request(_offeringId, _contactId);
        var highId = Guid.NewGuid();
        var rules = new[]
        {
            PricingRule(_offeringId, 40m, priority: 1),
            PricingRule(_offeringId, 55m, priority: 10, id: highId),
            PricingRule(_offeringId, 33m, priority: 5),
        };

        var result = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            rules,
            NoPriceBooks,
            NoDiscounts
        );

        result.WinningCandidateId.Should().Be(highId);
        result.Amount.Should().Be(55m);
    }

    [Fact]
    public void Evaluate_PricingRule_ConditionsNotMatched_IsIgnored()
    {
        var request = Request(_offeringId, _contactId);
        var rules = new[] { PricingRule(_offeringId, 45m, conditionsMatched: false) };
        var books = new[] { PriceBook(_offeringId, 60m) };

        var result = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            rules,
            books,
            NoDiscounts
        );

        result.WinningTier.Should().Be(PricingTier.PriceBook);
    }

    [Fact]
    public void Evaluate_PricingRule_ForDifferentOffering_IsIgnored()
    {
        var request = Request(_offeringId, _contactId);
        var rules = new[] { PricingRule(Guid.NewGuid(), 45m) };
        var books = new[] { PriceBook(_offeringId, 60m) };

        var result = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            rules,
            books,
            NoDiscounts
        );

        result.WinningTier.Should().Be(PricingTier.PriceBook);
    }

    [Fact]
    public void Evaluate_PricingRule_InDifferentCurrency_IsIgnored()
    {
        var request = Request(_offeringId, _contactId, currency: "USD");
        var rules = new[] { PricingRule(_offeringId, 45m, currency: "EUR") };
        var books = new[] { PriceBook(_offeringId, 60m, currency: "USD") };

        var result = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            rules,
            books,
            NoDiscounts
        );

        result.WinningTier.Should().Be(PricingTier.PriceBook);
    }

    [Fact]
    public void Evaluate_PricingRule_NotEffective_IsIgnored()
    {
        var request = Request(_offeringId, _contactId, asOfUtc: AsOf);
        var rules = new[] { PricingRule(_offeringId, 45m, effectiveFromUtc: AsOf.AddDays(1)) };
        var books = new[] { PriceBook(_offeringId, 60m) };

        var result = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            rules,
            books,
            NoDiscounts
        );

        result.WinningTier.Should().Be(PricingTier.PriceBook);
    }

    [Fact]
    public void Evaluate_PricingRule_Trace_MarksSupersededPriceBookEntries()
    {
        var request = Request(_offeringId, _contactId);
        var ruleId = Guid.NewGuid();
        var bookId = Guid.NewGuid();
        var rules = new[] { PricingRule(_offeringId, 45m, id: ruleId) };
        var books = new[] { PriceBook(_offeringId, 60m, id: bookId) };

        var result = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            rules,
            books,
            NoDiscounts
        );

        var bookEntry = result.Trace.Single(t => t.CandidateId == bookId);
        bookEntry.Applied.Should().BeFalse();
        bookEntry.Reason.Should().Contain(ruleId.ToString());
    }
}
