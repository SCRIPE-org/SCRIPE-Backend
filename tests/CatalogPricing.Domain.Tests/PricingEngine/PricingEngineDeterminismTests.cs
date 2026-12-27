using AstraFlow.Assertions;
using CatalogPricing.Domain.PricingEngine;
using static CatalogPricing.Domain.Tests.PricingEngine.PricingEngineTestFixtures;

namespace CatalogPricing.Domain.Tests.PricingEngine;

/// <summary>
/// Side-effect-freedom and order-independence. PricingEvaluator.Evaluate must produce identical
/// results - including identical trace ordering - regardless of the order candidate lists are
/// supplied in, and repeated evaluation of the same inputs must be idempotent (no hidden internal
/// state, no clock read, no mutation of the caller's lists).
/// </summary>
public sealed class PricingEngineDeterminismTests
{
    private readonly Guid _offeringId = Guid.NewGuid();
    private readonly Guid _contactId = Guid.NewGuid();

    [Fact]
    public void Evaluate_CalledTwiceWithIdenticalInputs_ProducesIdenticalResults()
    {
        var request = Request(_offeringId, _contactId);
        var books = new[] { PriceBook(_offeringId, 60m) };
        var discounts = new[] { PercentageDiscount(_offeringId, 0.10m) };

        var first = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            NoPricingRules,
            books,
            discounts
        );
        var second = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            NoPricingRules,
            books,
            discounts
        );

        first.Amount.Should().Be(second.Amount);
        first.WinningCandidateId.Should().Be(second.WinningCandidateId);
        first
            .Trace.Select(t => (t.Tier, t.CandidateId, t.Applied))
            .Should()
            .Equal(second.Trace.Select(t => (t.Tier, t.CandidateId, t.Applied)).ToArray());
    }

    [Fact]
    public void Evaluate_CandidateListOrder_DoesNotAffectTheWinner()
    {
        var request = Request(_offeringId, _contactId);
        var lowId = Guid.NewGuid();
        var highId = Guid.NewGuid();
        var rules = new[]
        {
            PricingRule(_offeringId, 40m, priority: 1, id: lowId),
            PricingRule(_offeringId, 55m, priority: 10, id: highId),
        };
        var reversedRules = rules.Reverse().ToArray();

        var forward = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            rules,
            NoPriceBooks,
            NoDiscounts
        );
        var reversed = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            reversedRules,
            NoPriceBooks,
            NoDiscounts
        );

        forward.WinningCandidateId.Should().Be(highId);
        reversed.WinningCandidateId.Should().Be(highId);
        forward.Amount.Should().Be(reversed.Amount);
    }

    [Fact]
    public void Evaluate_CandidateListOrder_ProducesIdenticalTraceOrdering()
    {
        var request = Request(_offeringId, _contactId);
        var books = new[]
        {
            PriceBook(_offeringId, 40m, priority: 1),
            PriceBook(_offeringId, 55m, priority: 10),
            PriceBook(_offeringId, 33m, priority: 5),
        };
        var shuffled = new[] { books[2], books[0], books[1] };

        var forward = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            NoPricingRules,
            books,
            NoDiscounts
        );
        var reordered = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            NoPricingRules,
            shuffled,
            NoDiscounts
        );

        forward
            .Trace.Select(t => t.CandidateId)
            .Should()
            .Equal(reordered.Trace.Select(t => t.CandidateId).ToArray());
    }

    [Fact]
    public void Evaluate_DiscountStackOrder_IsOrderIndependent_PriorityAloneDecides()
    {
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
        var reversedDiscounts = discounts.Reverse().ToArray();

        var forward = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            NoPricingRules,
            books,
            discounts
        );
        var reversed = PricingEvaluator.Evaluate(
            request,
            NoAgreementRates,
            NoPricingRules,
            books,
            reversedDiscounts
        );

        forward.Amount.Should().Be(reversed.Amount);
        forward.Amount.Should().Be(85m);
    }

    [Fact]
    public void Evaluate_DoesNotMutateItsInputCandidateLists()
    {
        var request = Request(_offeringId, _contactId);
        var books = new List<CandidatePriceBook> { PriceBook(_offeringId, 60m) };
        var originalCount = books.Count;
        var originalFirst = books[0];

        PricingEvaluator.Evaluate(request, NoAgreementRates, NoPricingRules, books, NoDiscounts);

        books.Count.Should().Be(originalCount);
        books[0].Should().Be(originalFirst);
    }
}
