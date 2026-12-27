using AstraFlow.Assertions;
using CatalogPricing.Domain.PricingEngine;
using static CatalogPricing.Domain.Tests.PricingEngine.PricingEngineTestFixtures;

namespace CatalogPricing.Domain.Tests.PricingEngine;

/// <summary>
/// Guard-clause and defensive-validation tests for the PricingEngine value types and for
/// PricingEvaluator.Evaluate's own wiring checks, mirroring ConflictEngineValidationTests.cs's
/// style for the sibling engine. Structural invariants (non-positive quantity, negative prices,
/// malformed currency codes, invalid effective-dating windows) throw at construction, matching
/// TimeInterval's own convention.
/// </summary>
public sealed class PricingEngineValidationTests
{
    private readonly Guid _offeringId = Guid.NewGuid();
    private readonly Guid _contactId = Guid.NewGuid();

    [Fact]
    public void PricingRequest_RejectsNonPositiveQuantity()
    {
        var act = () => new PricingRequest(_offeringId, _contactId, 0, OneHour, "USD", AsOf);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void PricingRequest_RejectsNonUtcAsOf()
    {
        var act = () => new PricingRequest(_offeringId, _contactId, 1, OneHour, "USD", DateTime.Now);

        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("us")]
    [InlineData("USDD")]
    [InlineData("usd")]
    public void PricingRequest_RejectsMalformedCurrencyCode(string currency)
    {
        var act = () => new PricingRequest(_offeringId, _contactId, 1, OneHour, currency, AsOf);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void CandidateAgreementRate_RejectsNegativeUnitPrice()
    {
        var act = () =>
            new CandidateAgreementRate(Guid.NewGuid(), _offeringId, _contactId, -1m, "USD", FarPast);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void CandidateAgreementRate_RejectsEffectiveToAtOrBeforeEffectiveFrom()
    {
        var act = () =>
            new CandidateAgreementRate(
                Guid.NewGuid(),
                _offeringId,
                _contactId,
                1m,
                "USD",
                AsOf,
                AsOf
            );

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void CandidatePricingRule_RejectsNegativeUnitPrice()
    {
        var act = () =>
            new CandidatePricingRule(Guid.NewGuid(), _offeringId, 0, true, -1m, "USD", FarPast);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void CandidatePriceBook_RejectsNegativeUnitPrice()
    {
        var act = () =>
            new CandidatePriceBook(
                Guid.NewGuid(),
                Guid.NewGuid(),
                _offeringId,
                0,
                -1m,
                "USD",
                FarPast
            );

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void CandidateDiscountRule_RejectsNegativeValue()
    {
        var act = () =>
            new CandidateDiscountRule(
                Guid.NewGuid(),
                _offeringId,
                0,
                StackingPolicy.Exclusive,
                DiscountCalculationType.PercentageOff,
                -0.1m,
                true,
                FarPast
            );

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void CandidateDiscountRule_PercentageOff_RejectsValueGreaterThanOne()
    {
        var act = () =>
            new CandidateDiscountRule(
                Guid.NewGuid(),
                _offeringId,
                0,
                StackingPolicy.Exclusive,
                DiscountCalculationType.PercentageOff,
                1.5m,
                true,
                FarPast
            );

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void CandidateDiscountRule_PercentageOff_RejectsACurrencyCode()
    {
        var act = () =>
            new CandidateDiscountRule(
                Guid.NewGuid(),
                _offeringId,
                0,
                StackingPolicy.Exclusive,
                DiscountCalculationType.PercentageOff,
                0.1m,
                true,
                FarPast,
                currencyCode: "USD"
            );

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void CandidateDiscountRule_AmountOff_RequiresACurrencyCode()
    {
        var act = () =>
            new CandidateDiscountRule(
                Guid.NewGuid(),
                _offeringId,
                0,
                StackingPolicy.Exclusive,
                DiscountCalculationType.AmountOff,
                5m,
                true,
                FarPast
            );

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Evaluate_ThrowsArgumentNullException_WhenRequestIsNull()
    {
        var act = () =>
            PricingEvaluator.Evaluate(
                null!,
                NoAgreementRates,
                NoPricingRules,
                NoPriceBooks,
                NoDiscounts
            );

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Evaluate_ThrowsArgumentNullException_WhenAgreementRatesIsNull()
    {
        var request = Request(_offeringId, _contactId);

        var act = () =>
            PricingEvaluator.Evaluate(request, null!, NoPricingRules, NoPriceBooks, NoDiscounts);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Evaluate_ThrowsArgumentNullException_WhenDiscountRulesIsNull()
    {
        var request = Request(_offeringId, _contactId);

        var act = () =>
            PricingEvaluator.Evaluate(
                request,
                NoAgreementRates,
                NoPricingRules,
                NoPriceBooks,
                null!
            );

        act.Should().Throw<ArgumentNullException>();
    }
}
