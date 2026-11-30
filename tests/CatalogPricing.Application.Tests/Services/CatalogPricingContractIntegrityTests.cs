using CatalogPricing.Application.Abstractions;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using CatalogPricing.Infrastructure.Services;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;

namespace CatalogPricing.Application.Tests.Services;

public class CatalogPricingContractIntegrityTests
{
    private readonly IPriceQuoteRepository _quotes = Substitute.For<IPriceQuoteRepository>();
    private readonly IPriceEntryRepository _priceEntries = Substitute.For<IPriceEntryRepository>();
    private readonly ICustomerAgreementRateRepository _agreements =
        Substitute.For<ICustomerAgreementRateRepository>();
    private readonly ICatalogPricingUnitOfWork _unitOfWork =
        Substitute.For<ICatalogPricingUnitOfWork>();

    private readonly CatalogPricingContract _sut;

    public CatalogPricingContractIntegrityTests()
    {
        _sut = new CatalogPricingContract(_quotes, _priceEntries, _agreements, _unitOfWork);
    }

    [Fact]
    public async Task ValidateOrResolveQuote_WithActiveValidQuote_ReturnsAuthorizedDto()
    {
        var tenantId = Guid.NewGuid();
        var quoteId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var partyId = Guid.NewGuid();

        var existingQuote = new PriceQuote
        {
            Id = quoteId,
            TenantId = tenantId,
            OfferingId = offeringId,
            PartyId = partyId,
            CurrencyCode = "SAR",
            GrandTotal = 1500m,
            Status = PriceQuoteStatus.Active,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(3),
        };

        _quotes.GetByIdAsync(quoteId, Arg.Any<CancellationToken>()).Returns(existingQuote);

        var result = await _sut.ValidateOrResolveQuoteAsync(
            tenantId,
            quoteId,
            offeringId,
            partyId,
            "SAR",
            1500m
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.QuoteId.Should().Be(quoteId);
        result.Value.GrandTotal.Should().Be(1500m);
        result.Value.CurrencyCode.Should().Be("SAR");
    }

    [Fact]
    public async Task ValidateOrResolveQuote_ClientAlteredPrice_FailsWithPriceMismatch()
    {
        var tenantId = Guid.NewGuid();
        var quoteId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var partyId = Guid.NewGuid();

        var existingQuote = new PriceQuote
        {
            Id = quoteId,
            TenantId = tenantId,
            OfferingId = offeringId,
            PartyId = partyId,
            CurrencyCode = "SAR",
            GrandTotal = 1500m,
            Status = PriceQuoteStatus.Active,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(3),
        };

        _quotes.GetByIdAsync(quoteId, Arg.Any<CancellationToken>()).Returns(existingQuote);

        // Client tampers with price, attempting to pay 800 SAR instead of 1500 SAR
        var result = await _sut.ValidateOrResolveQuoteAsync(
            tenantId,
            quoteId,
            offeringId,
            partyId,
            "SAR",
            800m
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("PriceMismatch");
    }

    [Fact]
    public async Task ValidateOrResolveQuote_ExpiredQuote_FailsWithQuoteExpired()
    {
        var tenantId = Guid.NewGuid();
        var quoteId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var partyId = Guid.NewGuid();

        var expiredQuote = new PriceQuote
        {
            Id = quoteId,
            TenantId = tenantId,
            OfferingId = offeringId,
            PartyId = partyId,
            CurrencyCode = "SAR",
            GrandTotal = 1500m,
            Status = PriceQuoteStatus.Active,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(-2), // Expired 2 days ago
        };

        _quotes.GetByIdAsync(quoteId, Arg.Any<CancellationToken>()).Returns(expiredQuote);

        var result = await _sut.ValidateOrResolveQuoteAsync(
            tenantId,
            quoteId,
            offeringId,
            partyId,
            "SAR",
            1500m
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("QuoteExpired");
    }

    [Fact]
    public async Task ValidateOrResolveQuote_OfferingMismatch_FailsWithOfferingMismatch()
    {
        var tenantId = Guid.NewGuid();
        var quoteId = Guid.NewGuid();
        var offeringA = Guid.NewGuid();
        var offeringB = Guid.NewGuid();
        var partyId = Guid.NewGuid();

        var quoteForOfferingA = new PriceQuote
        {
            Id = quoteId,
            TenantId = tenantId,
            OfferingId = offeringA,
            PartyId = partyId,
            CurrencyCode = "SAR",
            GrandTotal = 1500m,
            Status = PriceQuoteStatus.Active,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(5),
        };

        _quotes.GetByIdAsync(quoteId, Arg.Any<CancellationToken>()).Returns(quoteForOfferingA);

        // Requested for offeringB with quote calculated for offeringA
        var result = await _sut.ValidateOrResolveQuoteAsync(
            tenantId,
            quoteId,
            offeringB,
            partyId,
            "SAR",
            1500m
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("OfferingMismatch");
    }

    [Fact]
    public async Task ValidateOrResolveQuote_PayerMismatch_FailsWithPayerMismatch()
    {
        var tenantId = Guid.NewGuid();
        var quoteId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var partyA = Guid.NewGuid();
        var partyB = Guid.NewGuid();

        var quoteForPartyA = new PriceQuote
        {
            Id = quoteId,
            TenantId = tenantId,
            OfferingId = offeringId,
            PartyId = partyA,
            CurrencyCode = "SAR",
            GrandTotal = 1500m,
            Status = PriceQuoteStatus.Active,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(5),
        };

        _quotes.GetByIdAsync(quoteId, Arg.Any<CancellationToken>()).Returns(quoteForPartyA);

        // Requested for partyB with quote calculated for partyA
        var result = await _sut.ValidateOrResolveQuoteAsync(
            tenantId,
            quoteId,
            offeringId,
            partyB,
            "SAR",
            1500m
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("PayerMismatch");
    }

    [Fact]
    public async Task ValidateOrResolveQuote_CrossTenantQuote_FailsWithNotFound()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var quoteId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var partyId = Guid.NewGuid();

        var quoteTenantB = new PriceQuote
        {
            Id = quoteId,
            TenantId = tenantB, // Belongs to different tenant
            OfferingId = offeringId,
            PartyId = partyId,
            CurrencyCode = "SAR",
            GrandTotal = 1500m,
            Status = PriceQuoteStatus.Active,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(5),
        };

        _quotes.GetByIdAsync(quoteId, Arg.Any<CancellationToken>()).Returns(quoteTenantB);

        var result = await _sut.ValidateOrResolveQuoteAsync(
            tenantA,
            quoteId,
            offeringId,
            partyId,
            "SAR",
            1500m
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task ValidateOrResolveQuote_NoQuoteIdSupplied_ResolvesPriceFromPriceBookAndPersistsQuote()
    {
        var tenantId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var partyId = Guid.NewGuid();

        _agreements
            .GetByPartyAndOfferingAsync(partyId, offeringId, Arg.Any<CancellationToken>())
            .Returns(new List<CustomerAgreementRate>());

        var effectiveEntry = new EffectivePriceBookEntry(
            PriceBookId: Guid.NewGuid(),
            PriceBookVersionId: Guid.NewGuid(),
            OfferingId: offeringId,
            Priority: 10,
            UnitPrice: 1800m,
            CurrencyCode: "SAR",
            EffectiveFromUtc: DateTime.UtcNow.AddMonths(-1),
            EffectiveToUtc: null
        );

        _priceEntries
            .GetEffectiveByOfferingAsync(
                offeringId,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<EffectivePriceBookEntry> { effectiveEntry });

        var result = await _sut.ValidateOrResolveQuoteAsync(
            tenantId,
            null,
            offeringId,
            partyId,
            "SAR",
            null
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.GrandTotal.Should().Be(1800m);
        result.Value.CurrencyCode.Should().Be("SAR");

        // Verify that a real quote was created and persisted in CatalogPricing
        await _quotes
            .Received(1)
            .AddAsync(
                Arg.Is<PriceQuote>(q =>
                    q.TenantId == tenantId
                    && q.OfferingId == offeringId
                    && q.PartyId == partyId
                    && q.GrandTotal == 1800m
                    && q.QuoteNumber.StartsWith("QTE-")
                    && q.Status == PriceQuoteStatus.Active
                ),
                Arg.Any<CancellationToken>()
            );

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ValidateOrResolveQuote_NoQuoteAndNoPriceDefinition_FailsWithPriceDefinitionNotFound()
    {
        var tenantId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var partyId = Guid.NewGuid();

        _agreements
            .GetByPartyAndOfferingAsync(partyId, offeringId, Arg.Any<CancellationToken>())
            .Returns(new List<CustomerAgreementRate>());

        _priceEntries
            .GetEffectiveByOfferingAsync(
                offeringId,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<EffectivePriceBookEntry>());

        // Act: No quote, no agreement, no price book entry
        var result = await _sut.ValidateOrResolveQuoteAsync(
            tenantId,
            null,
            offeringId,
            partyId,
            "SAR",
            null
        );

        // Assert: Rejects fail-closed rather than fabricating 500m
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("PriceDefinitionNotFound");
        await _quotes.DidNotReceive().AddAsync(Arg.Any<PriceQuote>(), Arg.Any<CancellationToken>());
    }
}
