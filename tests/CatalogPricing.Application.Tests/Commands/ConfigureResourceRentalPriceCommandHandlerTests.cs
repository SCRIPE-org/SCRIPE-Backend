using CatalogPricing.Application.Abstractions;
using CatalogPricing.Application.Authorization;
using CatalogPricing.Application.Commands;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.Logging;

namespace CatalogPricing.Application.Tests.Commands;

public sealed class ConfigureResourceRentalPriceCommandHandlerTests
{
    private static readonly DateTime NowUtc = new(2026, 9, 18, 9, 0, 0, DateTimeKind.Utc);
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _resourceId = Guid.NewGuid();
    private readonly Guid _profileId = Guid.NewGuid();
    private readonly ICatalogItemRepository _catalogItems =
        Substitute.For<ICatalogItemRepository>();
    private readonly IOfferingRepository _offerings = Substitute.For<IOfferingRepository>();
    private readonly IResourceRentalOfferingRepository _rentals =
        Substitute.For<IResourceRentalOfferingRepository>();
    private readonly IPriceBookRepository _priceBooks = Substitute.For<IPriceBookRepository>();
    private readonly IPriceBookVersionRepository _versions =
        Substitute.For<IPriceBookVersionRepository>();
    private readonly IPriceEntryRepository _entries = Substitute.For<IPriceEntryRepository>();
    private readonly ITaxCategoryRepository _taxes = Substitute.For<ITaxCategoryRepository>();
    private readonly ISchedulableResourceReader _resources =
        Substitute.For<ISchedulableResourceReader>();
    private readonly IFacilityResourceProfileReader _profiles =
        Substitute.For<IFacilityResourceProfileReader>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly ICatalogPricingUnitOfWork _unitOfWork =
        Substitute.For<ICatalogPricingUnitOfWork>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _ids = Substitute.For<IIdEncryptionService>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    public ConfigureResourceRentalPriceCommandHandlerTests()
    {
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);
        _ids.TryDecrypt("resource").Returns(_resourceId);
        _ids.Encrypt(Arg.Any<Guid>()).Returns(call => call.Arg<Guid>().ToString("N"));
        _clock.UtcNow.Returns(NowUtc);
        _localizer[Arg.Any<string>()].Returns("localized");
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
                    "Court",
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
        _versions
            .GetByConfigurationIdempotencyKeyAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((PriceBookVersion?)null);
        _catalogItems
            .CodeExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);
    }

    [Fact]
    public async Task Handle_InitialConfiguration_CreatesOneCoherentPublishedCommercialGraph()
    {
        _rentals
            .GetByResourceIdForUpdateAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<ResourceRentalOffering>());

        var result = await Handler().Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.WasIdempotentReplay.Should().BeFalse();
        result.Value.UnitPrice.Should().Be(120m);
        result.Value.CurrencyCode.Should().Be("USD");
        await _rentals
            .Received(1)
            .AddAsync(
                Arg.Is<ResourceRentalOffering>(rental =>
                    rental.TenantId == _tenantId
                    && rental.ResourceId == _resourceId
                    && rental.PriceBookId.HasValue
                    && rental.Version == 1
                ),
                Arg.Any<CancellationToken>()
            );
        await _priceBooks
            .Received(1)
            .AddAsync(
                Arg.Is<PriceBook>(book =>
                    book.TenantId == _tenantId
                    && book.Status == PriceBookStatus.Active
                    && book.DefaultCurrencyCode == "USD"
                ),
                Arg.Any<CancellationToken>()
            );
        await _versions
            .Received(1)
            .AddAsync(
                Arg.Is<PriceBookVersion>(version =>
                    version.Status == PriceBookVersionStatus.Published
                    && version.VersionNumber == 1
                    && version.ConfigurationIdempotencyKey == "configuration-key"
                ),
                Arg.Any<CancellationToken>()
            );
        await _entries
            .Received(1)
            .AddAsync(
                Arg.Is<PriceEntry>(entry => entry.UnitPrice == 120m && entry.CurrencyCode == "USD"),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ReplacementConfiguration_ArchivesOldBookAndAdvancesTrackedRentalVersion()
    {
        var offeringId = Guid.NewGuid();
        var priorBookId = Guid.NewGuid();
        var rental = new ResourceRentalOffering
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            ResourceId = _resourceId,
            OfferingId = offeringId,
            PriceBookId = priorBookId,
            Version = 7,
        };
        var offering = new Offering
        {
            Id = offeringId,
            TenantId = _tenantId,
            CatalogItemId = Guid.NewGuid(),
            Name = "Court rental",
            DefaultCurrencyCode = "USD",
            Status = OfferingStatus.Published,
        };
        var priorBook = new PriceBook
        {
            Id = priorBookId,
            TenantId = _tenantId,
            Name = "Prior",
            Code = "PB-PRIOR",
            DefaultCurrencyCode = "USD",
            Status = PriceBookStatus.Active,
        };
        _rentals
            .GetByResourceIdForUpdateAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns([rental]);
        _offerings.GetByIdAsync(offeringId, Arg.Any<CancellationToken>()).Returns(offering);
        _priceBooks.GetByIdAsync(priorBookId, Arg.Any<CancellationToken>()).Returns(priorBook);

        var result = await Handler().Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        rental.Version.Should().Be(8);
        rental.PriceBookId.Should().NotBe(priorBookId);
        priorBook.Status.Should().Be(PriceBookStatus.Archived);
        _rentals.DidNotReceive().Update(Arg.Any<ResourceRentalOffering>());
        _priceBooks.DidNotReceive().Update(Arg.Any<PriceBook>());
        await _catalogItems
            .DidNotReceive()
            .AddAsync(Arg.Any<CatalogItem>(), Arg.Any<CancellationToken>());
        await _offerings
            .DidNotReceive()
            .AddAsync(Arg.Any<Offering>(), Arg.Any<CancellationToken>());
    }

    private ConfigureResourceRentalPriceCommandHandler Handler() =>
        new(
            _catalogItems,
            _offerings,
            _rentals,
            _priceBooks,
            _versions,
            _entries,
            _taxes,
            _resources,
            new CatalogPricingOperationalScopeGuard(_currentUser, _profiles, _scopeResolver),
            _unitOfWork,
            _currentUser,
            _ids,
            _clock,
            _localizer,
            Substitute.For<ILogger<ConfigureResourceRentalPriceCommandHandler>>()
        );

    private static ConfigureResourceRentalPriceCommand Command(DateTime? effectiveFromUtc = null) =>
        new(
            "resource",
            "Court rental",
            "usd",
            120m,
            effectiveFromUtc ?? NowUtc.AddMinutes(1),
            30,
            180,
            30,
            null,
            "configuration-key"
        );

    [Fact]
    public async Task Handle_EffectiveFromWithinFiveMinuteClockSkew_Succeeds()
    {
        _rentals
            .GetByResourceIdForUpdateAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<ResourceRentalOffering>());

        var fourMinPast = await Handler()
            .Handle(Command(NowUtc.AddMinutes(-4)), CancellationToken.None);
        fourMinPast.IsSuccess.Should().BeTrue();

        var exactFiveMinPast = await Handler()
            .Handle(Command(NowUtc.AddMinutes(-5)), CancellationToken.None);
        exactFiveMinPast.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_EffectiveFromBeyondFiveMinuteClockSkew_FailsValidation()
    {
        var sixMinPast = await Handler()
            .Handle(Command(NowUtc.AddMinutes(-6)), CancellationToken.None);
        sixMinPast.IsSuccess.Should().BeFalse();
        sixMinPast.Error.Code.Should().Be(ErrorCodes.ValidationFailed);

        var fiveMinPlusOneTickPast = await Handler()
            .Handle(Command(NowUtc.AddMinutes(-5).AddTicks(-1)), CancellationToken.None);
        fiveMinPlusOneTickPast.IsSuccess.Should().BeFalse();
        fiveMinPlusOneTickPast.Error.Code.Should().Be(ErrorCodes.ValidationFailed);

        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
