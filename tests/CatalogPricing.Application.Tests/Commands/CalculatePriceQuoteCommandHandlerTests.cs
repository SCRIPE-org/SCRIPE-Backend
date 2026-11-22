using CatalogPricing.Application.Abstractions;
using CatalogPricing.Application.Authorization;
using CatalogPricing.Application.Commands;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CatalogPricing.Application.Tests.Commands;

public sealed class CalculatePriceQuoteCommandHandlerTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _offeringId = Guid.NewGuid();
    private readonly Guid _resourceId = Guid.NewGuid();
    private readonly Guid _profileId = Guid.NewGuid();
    private readonly Guid _partyId = Guid.NewGuid();
    private readonly IOfferingRepository _offerings = Substitute.For<IOfferingRepository>();
    private readonly IResourceRentalOfferingRepository _rentals =
        Substitute.For<IResourceRentalOfferingRepository>();
    private readonly ICustomerAgreementRateRepository _agreements =
        Substitute.For<ICustomerAgreementRateRepository>();
    private readonly IPricingRuleRepository _rules = Substitute.For<IPricingRuleRepository>();
    private readonly IDiscountRuleRepository _discounts = Substitute.For<IDiscountRuleRepository>();
    private readonly IPriceEntryRepository _entries = Substitute.For<IPriceEntryRepository>();
    private readonly ITaxCategoryRepository _taxes = Substitute.For<ITaxCategoryRepository>();
    private readonly IPriceQuoteRepository _quotes = Substitute.For<IPriceQuoteRepository>();
    private readonly IPriceQuoteLineRepository _quoteLines =
        Substitute.For<IPriceQuoteLineRepository>();
    private readonly ICatalogPricingUnitOfWork _unitOfWork =
        Substitute.For<ICatalogPricingUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _ids = Substitute.For<IIdEncryptionService>();
    private readonly IPartyReader _parties = Substitute.For<IPartyReader>();
    private readonly ISchedulableResourceReader _resources =
        Substitute.For<ISchedulableResourceReader>();
    private readonly IFacilityResourceProfileReader _profiles =
        Substitute.For<IFacilityResourceProfileReader>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly CalculatePriceQuoteCommandHandler _handler;

    private static readonly DateTime NowUtc = new(2026, 9, 17, 10, 0, 0, DateTimeKind.Utc);

    public CalculatePriceQuoteCommandHandlerTests()
    {
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.HasPermission("catalog-pricing.calculate-quote.view").Returns(true);
        _clock.UtcNow.Returns(NowUtc);
        _ids.TryDecrypt("offering").Returns(_offeringId);
        _ids.TryDecrypt("resource").Returns(_resourceId);
        _ids.TryDecrypt("party").Returns(_partyId);
        _ids.Encrypt(Arg.Any<Guid>()).Returns(call => call.Arg<Guid>().ToString("N"));
        _localizer[Arg.Any<string>()].Returns("localized");
        _localizer[Arg.Any<string>(), Arg.Any<object>()].Returns("localized");

        _offerings
            .GetByIdAsync(_offeringId, Arg.Any<CancellationToken>())
            .Returns(
                new Offering
                {
                    Id = _offeringId,
                    TenantId = _tenantId,
                    Name = "Court rental",
                    CatalogItemId = Guid.NewGuid(),
                    DefaultCurrencyCode = "USD",
                    Status = OfferingStatus.Published,
                }
            );
        _rentals
            .GetByOfferingIdAsync(_offeringId, Arg.Any<CancellationToken>())
            .Returns(
                new ResourceRentalOffering
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    OfferingId = _offeringId,
                    ResourceId = _resourceId,
                }
            );
        _resources
            .GetByIdAsync(_tenantId, _resourceId, Arg.Any<CancellationToken>())
            .Returns(
                new SchedulableResourceSummary(
                    _resourceId,
                    _tenantId,
                    _profileId,
                    IsPublished: true
                )
            );
        _profiles
            .GetByIdAsync(_tenantId, _profileId, Arg.Any<CancellationToken>())
            .Returns(
                new FacilityResourceProfileSummary(
                    _profileId,
                    _tenantId,
                    "Court profile",
                    true,
                    true,
                    1,
                    Guid.NewGuid(),
                    Guid.NewGuid()
                )
            );
        _scopeResolver
            .CanAccessAsync(
                _tenantId,
                Arg.Any<OperationalScopeTarget>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _parties
            .GetByIdAsync(_tenantId, _partyId, Arg.Any<CancellationToken>())
            .Returns(new PartySummary(_partyId, _tenantId, "Customer"));
        _agreements
            .GetByPartyAndOfferingAsync(_partyId, _offeringId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<CustomerAgreementRate>());
        _rules
            .GetByOfferingIdAsync(_offeringId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<PricingRule>());
        _discounts
            .GetByOfferingIdAsync(_offeringId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<DiscountRule>());
        _entries
            .GetEffectiveByOfferingAsync(_offeringId, NowUtc, Arg.Any<CancellationToken>())
            .Returns([
                new EffectivePriceBookEntry(
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    _offeringId,
                    10,
                    25m,
                    "USD",
                    NowUtc.AddDays(-1),
                    null
                ),
            ]);
        _quotes
            .GetByCalculationIdempotencyKeyAsync("quote-key", Arg.Any<CancellationToken>())
            .Returns((PriceQuote?)null);
        _quotes
            .QuoteNumberExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);

        _handler = new CalculatePriceQuoteCommandHandler(
            _offerings,
            _rentals,
            _agreements,
            _rules,
            _discounts,
            _entries,
            _taxes,
            _quotes,
            _quoteLines,
            _unitOfWork,
            _currentUser,
            _ids,
            _parties,
            _resources,
            new CatalogPricingOperationalScopeGuard(_currentUser, _profiles, _scopeResolver),
            _clock,
            _localizer,
            Substitute.For<ILogger<CalculatePriceQuoteCommandHandler>>()
        );
    }

    [Fact]
    public async Task Handle_CalculatesPublishedEffectivePriceBookQuote_AndPersistsServerTotal()
    {
        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.SubtotalAmount.Should().Be(50m);
        result.Value.GrandTotal.Should().Be(50m);
        result.Value.TaxAmount.Should().Be(0m);
        result
            .Value.Lines.Should()
            .ContainSingle(line =>
                line.LineType == PriceQuoteLineType.BaseCharge && line.Amount == 50m
            );
        await _quotes
            .Received(1)
            .AddAsync(
                Arg.Is<PriceQuote>(quote =>
                    quote.PartyId == _partyId
                    && quote.OfferingId == _offeringId
                    && quote.GrandTotal == 50m
                    && quote.SchedulableResourceId == _resourceId
                    && quote.CalculationIdempotencyKey == "quote-key"
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_WhenConditionalRuleExists_FailsClosedWithoutWritingAnInventedPrice()
    {
        _rules
            .GetByOfferingIdAsync(_offeringId, Arg.Any<CancellationToken>())
            .Returns([
                new PricingRule
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    OfferingId = _offeringId,
                    ConditionJson = "{\"day\":\"Monday\"}",
                    CurrencyCode = "USD",
                },
            ]);

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        await _quotes.DidNotReceive().AddAsync(Arg.Any<PriceQuote>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenResourceIsOutsideOperationalScope_ReturnsNonEnumeratingFailure()
    {
        _scopeResolver
            .CanAccessAsync(
                _tenantId,
                Arg.Any<OperationalScopeTarget>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        await _quotes.DidNotReceive().AddAsync(Arg.Any<PriceQuote>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenIdempotencyKeyWasUsedForDifferentPayload_ReturnsConflictWithoutReplayingQuote()
    {
        _quotes
            .GetByCalculationIdempotencyKeyAsync("quote-key", Arg.Any<CancellationToken>())
            .Returns(
                new PriceQuote
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    QuoteNumber = "QTE-1",
                    CalculationIdempotencyKey = "quote-key",
                    OfferingId = _offeringId,
                    SchedulableResourceId = _resourceId,
                    PartyId = _partyId,
                    Quantity = 1,
                    RequestedStartUtc = NowUtc.AddDays(1),
                    RequestedEndUtc = NowUtc.AddDays(1).AddHours(1),
                    CurrencyCode = "USD",
                    ExpiresAtUtc = NowUtc.AddMinutes(30),
                    Status = PriceQuoteStatus.Active,
                }
            );

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        await _quoteLines
            .DidNotReceive()
            .GetByQuoteIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _quotes.DidNotReceive().AddAsync(Arg.Any<PriceQuote>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenReplayResourceScopeWasRevoked_ReturnsNotFoundWithoutReadingQuoteLines()
    {
        _quotes
            .GetByCalculationIdempotencyKeyAsync("quote-key", Arg.Any<CancellationToken>())
            .Returns(ExistingQuote());
        _scopeResolver
            .CanAccessAsync(
                _tenantId,
                Arg.Any<OperationalScopeTarget>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _quoteLines
            .DidNotReceive()
            .GetByQuoteIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenConcurrentSameKeyWinnerHasDifferentPayload_ReturnsConflict()
    {
        var winner = ExistingQuote();
        winner.Quantity = 3;
        var reads = 0;
        _quotes
            .GetByCalculationIdempotencyKeyAsync("quote-key", Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(++reads == 1 ? null : winner));
        _unitOfWork
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromException<int>(new DbUpdateException("Synthetic unique-key race.")));

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        await _quoteLines
            .DidNotReceive()
            .GetByQuoteIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenSaveFailsWithoutAReplayWinner_PropagatesDatabaseFailure()
    {
        var exception = new DbUpdateException("Synthetic unrelated database failure.");
        _unitOfWork
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromException<int>(exception));

        var actual = await Assert.ThrowsAsync<DbUpdateException>(() =>
            _handler.Handle(Command(), CancellationToken.None)
        );

        actual.Should().BeSameAs(exception);
    }

    private PriceQuote ExistingQuote() =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            QuoteNumber = "QTE-1",
            CalculationIdempotencyKey = "quote-key",
            OfferingId = _offeringId,
            SchedulableResourceId = _resourceId,
            PartyId = _partyId,
            Quantity = 2,
            RequestedStartUtc = NowUtc.AddDays(1),
            RequestedEndUtc = NowUtc.AddDays(1).AddHours(1),
            CurrencyCode = "USD",
            ExpiresAtUtc = NowUtc.AddMinutes(30),
            Status = PriceQuoteStatus.Active,
        };

    private static CalculatePriceQuoteCommand Command() =>
        new(
            "offering",
            "resource",
            "party",
            2,
            NowUtc.AddDays(1),
            NowUtc.AddDays(1).AddHours(1),
            "USD",
            NowUtc.AddMinutes(30),
            "quote-key"
        );
}
