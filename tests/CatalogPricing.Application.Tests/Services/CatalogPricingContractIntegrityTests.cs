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
        var contactId = Guid.NewGuid();

        var existingQuote = new PriceQuote
        {
            Id = quoteId,
            TenantId = tenantId,
            OfferingId = offeringId,
            ContactId = contactId,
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
            contactId,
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
        var contactId = Guid.NewGuid();

        var existingQuote = new PriceQuote
        {
            Id = quoteId,
            TenantId = tenantId,
            OfferingId = offeringId,
            ContactId = contactId,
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
            contactId,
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
        var contactId = Guid.NewGuid();

        var expiredQuote = new PriceQuote
        {
            Id = quoteId,
            TenantId = tenantId,
            OfferingId = offeringId,
            ContactId = contactId,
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
            contactId,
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
        var contactId = Guid.NewGuid();

        var quoteForOfferingA = new PriceQuote
        {
            Id = quoteId,
            TenantId = tenantId,
            OfferingId = offeringA,
            ContactId = contactId,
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
            contactId,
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
        var contactA = Guid.NewGuid();
        var contactB = Guid.NewGuid();

        var quoteForContactA = new PriceQuote
        {
            Id = quoteId,
            TenantId = tenantId,
            OfferingId = offeringId,
            ContactId = contactA,
            CurrencyCode = "SAR",
            GrandTotal = 1500m,
            Status = PriceQuoteStatus.Active,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(5),
        };

        _quotes.GetByIdAsync(quoteId, Arg.Any<CancellationToken>()).Returns(quoteForContactA);

        // Requested for contactB with quote calculated for contactA
        var result = await _sut.ValidateOrResolveQuoteAsync(
            tenantId,
            quoteId,
            offeringId,
            contactB,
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
        var contactId = Guid.NewGuid();

        var quoteTenantB = new PriceQuote
        {
            Id = quoteId,
            TenantId = tenantB, // Belongs to different tenant
            OfferingId = offeringId,
            ContactId = contactId,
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
            contactId,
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
        var contactId = Guid.NewGuid();

        _agreements
            .GetByContactAndOfferingAsync(contactId, offeringId, Arg.Any<CancellationToken>())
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
            contactId,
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
                    && q.ContactId == contactId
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
        var contactId = Guid.NewGuid();

        _agreements
            .GetByContactAndOfferingAsync(contactId, offeringId, Arg.Any<CancellationToken>())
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
            contactId,
            "SAR",
            null
        );

        // Assert: Rejects fail-closed rather than fabricating 500m
        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("PriceDefinitionNotFound");
        await _quotes.DidNotReceive().AddAsync(Arg.Any<PriceQuote>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ValidateOrResolveQuote_CreatesDistinctAutoQuoteKeys_PersistsLinesAndInheritsOfferingScope()
    {
        var tenantId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        var siteId = Guid.NewGuid();
        var departmentId = Guid.NewGuid();

        var quotes = Substitute.For<IPriceQuoteRepository>();
        var quoteLines = Substitute.For<IPriceQuoteLineRepository>();
        var offerings = Substitute.For<IOfferingRepository>();
        var priceEntries = Substitute.For<IPriceEntryRepository>();
        var agreements = Substitute.For<ICustomerAgreementRateRepository>();
        var unitOfWork = Substitute.For<ICatalogPricingUnitOfWork>();

        offerings
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(
                new Offering
                {
                    Id = offeringId,
                    TenantId = tenantId,
                    Status = OfferingStatus.Published,
                    BranchId = branchId,
                    SiteId = siteId,
                    DepartmentId = departmentId,
                    DefaultCurrencyCode = "SAR",
                }
            );
        agreements
            .GetByContactAndOfferingAsync(contactId, offeringId, Arg.Any<CancellationToken>())
            .Returns(new List<CustomerAgreementRate>());
        priceEntries
            .GetEffectiveByOfferingAsync(
                offeringId,
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([
                new EffectivePriceBookEntry(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    offeringId,
                    Priority: 10,
                    UnitPrice: 1200m,
                    CurrencyCode: "SAR",
                    EffectiveFromUtc: DateTime.UtcNow.AddDays(-1),
                    EffectiveToUtc: null
                ),
            ]);

        var createdQuotes = new List<PriceQuote>();
        await quotes.AddAsync(
            Arg.Do<PriceQuote>(q => createdQuotes.Add(q)),
            Arg.Any<CancellationToken>()
        );
        var createdLines = new List<PriceQuoteLine>();
        await quoteLines.AddAsync(
            Arg.Do<PriceQuoteLine>(l => createdLines.Add(l)),
            Arg.Any<CancellationToken>()
        );

        var contract = new CatalogPricingContract(
            quotes,
            priceEntries,
            agreements,
            unitOfWork,
            quoteLines,
            offerings
        );

        var first = await contract.ValidateOrResolveQuoteAsync(
            tenantId,
            null,
            offeringId,
            contactId,
            "SAR",
            null
        );
        var second = await contract.ValidateOrResolveQuoteAsync(
            tenantId,
            null,
            offeringId,
            contactId,
            "SAR",
            null
        );

        first.IsSuccess.Should().BeTrue();
        second.IsSuccess.Should().BeTrue();
        createdQuotes.Should().HaveCount(2);
        createdQuotes[0].CalculationIdempotencyKey.Should().StartWith("AUTO-");
        createdQuotes[0]
            .CalculationIdempotencyKey.Should()
            .NotBe(createdQuotes[1].CalculationIdempotencyKey);
        createdQuotes
            .Should()
            .OnlyContain(q =>
                q.BranchId == branchId && q.SiteId == siteId && q.DepartmentId == departmentId
            );
        createdLines.Should().HaveCount(2);
        createdLines
            .Should()
            .OnlyContain(l => l.LineType == PriceQuoteLineType.BaseCharge && l.Amount == 1200m);
    }

    [Fact]
    public async Task ValidateOrResolveQuote_RejectsDeletedOfferingAndEmptyContactId()
    {
        var tenantId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var offerings = Substitute.For<IOfferingRepository>();
        offerings
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(
                new Offering
                {
                    Id = offeringId,
                    TenantId = tenantId,
                    IsDeleted = true,
                    Status = OfferingStatus.Published,
                    DefaultCurrencyCode = "SAR",
                }
            );

        var contract = new CatalogPricingContract(
            Substitute.For<IPriceQuoteRepository>(),
            Substitute.For<IPriceEntryRepository>(),
            Substitute.For<ICustomerAgreementRateRepository>(),
            Substitute.For<ICatalogPricingUnitOfWork>(),
            Substitute.For<IPriceQuoteLineRepository>(),
            offerings
        );

        var emptyContactResult = await contract.ValidateOrResolveQuoteAsync(
            tenantId,
            null,
            offeringId,
            Guid.Empty,
            "SAR",
            null
        );
        var deletedOfferingResult = await contract.ValidateOrResolveQuoteAsync(
            tenantId,
            null,
            offeringId,
            Guid.NewGuid(),
            "SAR",
            null
        );

        emptyContactResult.IsSuccess.Should().BeFalse();
        emptyContactResult.Error.Code.Should().Be(ErrorCodes.Required);
        deletedOfferingResult.IsSuccess.Should().BeFalse();
        deletedOfferingResult.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task ValidateOrResolveQuote_WhenCatalogPricingDisabled_FailsWithFeatureDisabledAndWritesNothing()
    {
        var tenantId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        var quotes = Substitute.For<IPriceQuoteRepository>();
        var quoteLines = Substitute.For<IPriceQuoteLineRepository>();
        var unitOfWork = Substitute.For<ICatalogPricingUnitOfWork>();
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(tenantId, "CatalogPricing.Enabled", Arg.Any<CancellationToken>())
            .Returns(false);

        var contract = new CatalogPricingContract(
            quotes,
            Substitute.For<IPriceEntryRepository>(),
            Substitute.For<ICustomerAgreementRateRepository>(),
            unitOfWork,
            quoteLines,
            Substitute.For<IOfferingRepository>(),
            featureChecker
        );

        var result = await contract.ValidateOrResolveQuoteAsync(
            tenantId,
            null,
            offeringId,
            contactId,
            "SAR",
            null
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.FeatureDisabled);
        await quotes.DidNotReceive().AddAsync(Arg.Any<PriceQuote>(), Arg.Any<CancellationToken>());
        await quoteLines
            .DidNotReceive()
            .AddAsync(Arg.Any<PriceQuoteLine>(), Arg.Any<CancellationToken>());
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("US")]
    [InlineData("12A")]
    public async Task ValidateOrResolveQuote_WhenCurrencyMissingOrInvalid_FailsValidationWithoutFabricatingSar(
        string invalidCurrency
    )
    {
        var result = await _sut.ValidateOrResolveQuoteAsync(
            Guid.NewGuid(),
            null,
            Guid.NewGuid(),
            Guid.NewGuid(),
            invalidCurrency,
            null
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidFormat);
        await _quotes.DidNotReceive().AddAsync(Arg.Any<PriceQuote>(), Arg.Any<CancellationToken>());
    }
}
