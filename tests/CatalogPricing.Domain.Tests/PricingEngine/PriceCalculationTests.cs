using AstraFlow.Assertions;
using CatalogPricing.Domain.PricingEngine;

namespace CatalogPricing.Domain.Tests.PricingEngine;

/// <summary>
/// Type-level tests for the PriceCalculation result shape itself, mirroring
/// ConflictEvaluationTests.cs's own style for the sibling engine's ConflictEvaluation type.
/// </summary>
public sealed class PriceCalculationTests
{
    private readonly Guid _offeringId = Guid.NewGuid();
    private readonly Guid _contactId = Guid.NewGuid();

    [Fact]
    public void Priced_HasIsPricedTrue_AndNoRejectionReason()
    {
        var result = PriceCalculation.Priced(
            _offeringId,
            _contactId,
            "USD",
            subtotal: 100m,
            discountTotal: 10m,
            amount: 90m,
            PricingTier.PriceBook,
            Guid.NewGuid(),
            "priced",
            Array.Empty<PricingTraceEntry>()
        );

        result.IsPriced.Should().BeTrue();
        result.RejectionReason.Should().BeNull();
        result.Amount.Should().Be(90m);
    }

    [Fact]
    public void Unpriceable_HasIsPricedFalse_AndNoAmountOrCurrencyOrWinner()
    {
        var result = PriceCalculation.Unpriceable(
            _offeringId,
            _contactId,
            PricingRejectionReason.NoApplicablePriceSource,
            "unpriceable",
            Array.Empty<PricingTraceEntry>()
        );

        result.IsPriced.Should().BeFalse();
        result.Amount.Should().BeNull();
        result.CurrencyCode.Should().BeNull();
        result.Subtotal.Should().BeNull();
        result.DiscountTotal.Should().BeNull();
        result.WinningTier.Should().BeNull();
        result.WinningCandidateId.Should().BeNull();
        result.RejectionReason.Should().Be(PricingRejectionReason.NoApplicablePriceSource);
    }

    [Fact]
    public void Priced_RoundingAdjustment_IsAmountMinusSubtotalMinusDiscountTotal()
    {
        var result = PriceCalculation.Priced(
            _offeringId,
            _contactId,
            "USD",
            subtotal: 10.005m,
            discountTotal: 0m,
            amount: 10.01m,
            PricingTier.PriceBook,
            Guid.NewGuid(),
            "priced",
            Array.Empty<PricingTraceEntry>()
        );

        result.RoundingAdjustment.Should().Be(0.005m);
    }

    [Fact]
    public void Priced_And_Unpriceable_CarryTheOfferingAndContactIds()
    {
        var priced = PriceCalculation.Priced(
            _offeringId,
            _contactId,
            "USD",
            100m,
            0m,
            100m,
            PricingTier.PriceBook,
            Guid.NewGuid(),
            "x",
            Array.Empty<PricingTraceEntry>()
        );
        var unpriceable = PriceCalculation.Unpriceable(
            _offeringId,
            _contactId,
            PricingRejectionReason.NoApplicablePriceSource,
            "x",
            Array.Empty<PricingTraceEntry>()
        );

        priced.OfferingId.Should().Be(_offeringId);
        priced.ContactId.Should().Be(_contactId);
        unpriceable.OfferingId.Should().Be(_offeringId);
        unpriceable.ContactId.Should().Be(_contactId);
    }

    [Fact]
    public void PricingTraceEntry_RejectsNullOrWhitespaceReason()
    {
        var act = () => new PricingTraceEntry(PricingTier.PriceBook, Guid.NewGuid(), false, "   ");

        act.Should().Throw<ArgumentException>();
    }
}
