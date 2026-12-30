using CatalogPricing.Application.Abstractions;
using CatalogPricing.Application.Authorization;
using CatalogPricing.Application.DTOs;
using CatalogPricing.Application.Queries;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Localization;

namespace CatalogPricing.Application.Tests.Queries;

public sealed class GetResourceRentalPriceConfigurationQueryHandlerTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _resourceId = Guid.NewGuid();
    private readonly Guid _profileId = Guid.NewGuid();
    private readonly IResourceRentalOfferingRepository _rentals =
        Substitute.For<IResourceRentalOfferingRepository>();
    private readonly IOfferingRepository _offerings = Substitute.For<IOfferingRepository>();
    private readonly IPriceBookRepository _books = Substitute.For<IPriceBookRepository>();
    private readonly IPriceBookVersionRepository _versions =
        Substitute.For<IPriceBookVersionRepository>();
    private readonly IPriceEntryRepository _entries = Substitute.For<IPriceEntryRepository>();
    private readonly ISchedulableResourceReader _resources =
        Substitute.For<ISchedulableResourceReader>();
    private readonly IFacilityResourceProfileReader _profiles =
        Substitute.For<IFacilityResourceProfileReader>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IIdEncryptionService _ids = Substitute.For<IIdEncryptionService>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();

    public GetResourceRentalPriceConfigurationQueryHandlerTests()
    {
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.HasPermission("catalog-pricing.view-commercials.view").Returns(true);
        _ids.TryDecrypt("resource").Returns(_resourceId);
        _ids.Encrypt(Arg.Any<Guid>()).Returns(call => call.Arg<Guid>().ToString("N"));
        _localizer[Arg.Any<string>()].Returns("localized");
        _resources
            .GetByIdAsync(_tenantId, _resourceId, Arg.Any<CancellationToken>())
            .Returns(new SchedulableResourceSummary(_resourceId, _tenantId, _profileId, true));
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
    }

    [Fact]
    public async Task Handle_ReturnsOnlyTheScopedResourceCurrentPublishedPrice()
    {
        var offeringId = Guid.NewGuid();
        var bookId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        _rentals
            .GetByResourceIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns([
                new ResourceRentalOffering
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    ResourceId = _resourceId,
                    OfferingId = offeringId,
                    PriceBookId = bookId,
                    MinDurationMinutes = 30,
                    MaxDurationMinutes = 180,
                    IncrementMinutes = 30,
                },
            ]);
        _offerings
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(
                new Offering
                {
                    Id = offeringId,
                    TenantId = _tenantId,
                    CatalogItemId = Guid.NewGuid(),
                    Name = "Court rental",
                    DefaultCurrencyCode = "USD",
                    Status = OfferingStatus.Published,
                }
            );
        _books
            .GetByIdAsync(bookId, Arg.Any<CancellationToken>())
            .Returns(
                new PriceBook
                {
                    Id = bookId,
                    TenantId = _tenantId,
                    Name = "Standard",
                    Code = "PB-STANDARD",
                    DefaultCurrencyCode = "USD",
                    Status = PriceBookStatus.Active,
                }
            );
        _versions
            .GetByPriceBookIdAsync(bookId, Arg.Any<CancellationToken>())
            .Returns([
                new PriceBookVersion
                {
                    Id = versionId,
                    TenantId = _tenantId,
                    PriceBookId = bookId,
                    VersionNumber = 1,
                    Status = PriceBookVersionStatus.Published,
                    EffectiveFromUtc = new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc),
                },
            ]);
        _entries
            .GetByVersionAndOfferingAsync(versionId, offeringId, Arg.Any<CancellationToken>())
            .Returns(
                new PriceEntry
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    PriceBookVersionId = versionId,
                    OfferingId = offeringId,
                    UnitPrice = 120m,
                    CurrencyCode = "USD",
                }
            );

        var result = await Handler()
            .Handle(
                new GetResourceRentalPriceConfigurationQuery("resource"),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeTrue();
        result.Value.Configured.Should().BeTrue();
        result.Value.DisplayName.Should().Be("Court rental");
        result.Value.CurrencyCode.Should().Be("USD");
        result.Value.UnitPrice.Should().Be(120m);
        result
            .Value.EffectiveFromUtc.Should()
            .Be(new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc));
        result.Value.MinDurationMinutes.Should().Be(30);
    }

    [Fact]
    public async Task Handle_WhenExplicitZeroPriceConfiguredWithAuthoritativeCurrency_ReturnsConfiguredZero()
    {
        var offeringId = Guid.NewGuid();
        var bookId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        _rentals
            .GetByResourceIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns([
                new ResourceRentalOffering
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    ResourceId = _resourceId,
                    OfferingId = offeringId,
                    PriceBookId = bookId,
                    MinDurationMinutes = 60,
                    MaxDurationMinutes = 120,
                    IncrementMinutes = 60,
                },
            ]);
        _offerings
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(
                new Offering
                {
                    Id = offeringId,
                    TenantId = _tenantId,
                    CatalogItemId = Guid.NewGuid(),
                    Name = "Community Court",
                    DefaultCurrencyCode = "EGP",
                    Status = OfferingStatus.Published,
                }
            );
        _books
            .GetByIdAsync(bookId, Arg.Any<CancellationToken>())
            .Returns(
                new PriceBook
                {
                    Id = bookId,
                    TenantId = _tenantId,
                    Name = "Community",
                    Code = "PB-COMMUNITY",
                    DefaultCurrencyCode = "EGP",
                    Status = PriceBookStatus.Active,
                }
            );
        _versions
            .GetByPriceBookIdAsync(bookId, Arg.Any<CancellationToken>())
            .Returns([
                new PriceBookVersion
                {
                    Id = versionId,
                    TenantId = _tenantId,
                    PriceBookId = bookId,
                    VersionNumber = 1,
                    Status = PriceBookVersionStatus.Published,
                    EffectiveFromUtc = new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc),
                },
            ]);
        _entries
            .GetByVersionAndOfferingAsync(versionId, offeringId, Arg.Any<CancellationToken>())
            .Returns(
                new PriceEntry
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    PriceBookVersionId = versionId,
                    OfferingId = offeringId,
                    UnitPrice = 0m,
                    CurrencyCode = "EGP",
                }
            );

        var result = await Handler()
            .Handle(
                new GetResourceRentalPriceConfigurationQuery("resource"),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeTrue();
        result.Value.Configured.Should().BeTrue();
        result.Value.UnitPrice.Should().Be(0m);
        result.Value.CurrencyCode.Should().Be("EGP");
    }

    [Fact]
    public async Task Handle_WhenAuthorizedResourceExistsWithoutConfiguredPrice_ReturnsTypedUnconfigured200WithoutFakePriceOrCurrency()
    {
        _rentals.GetByResourceIdAsync(_resourceId, Arg.Any<CancellationToken>()).Returns([]);

        var result = await Handler()
            .Handle(
                new GetResourceRentalPriceConfigurationQuery("resource"),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeTrue();
        result.Value.Configured.Should().BeFalse();
        result.Value.SchedulableResourceId.Should().Be(_resourceId.ToString("N"));
        result.Value.UnitPrice.Should().BeNull();
        result.Value.CurrencyCode.Should().BeNull();
        result.Value.OfferingId.Should().BeNull();
        result.Value.EffectiveFromUtc.Should().BeNull();
    }

    [Fact]
    public async Task Handle_WhenResourceDoesNotExistInTenant_ReturnsNotFound()
    {
        _resources
            .GetByIdAsync(_tenantId, _resourceId, Arg.Any<CancellationToken>())
            .Returns(Core.Application.Common.Error.NotFound("NotFound", "Resource not found."));

        var result = await Handler()
            .Handle(
                new GetResourceRentalPriceConfigurationQuery("resource"),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(Core.Application.Common.ErrorType.NotFound);
    }

    [Fact]
    public async Task Handle_WhenUserLacksPermissionOrTenantContext_FailsClosedBeforeReadingResource()
    {
        _currentUser.HasPermission("catalog-pricing.view-commercials.view").Returns(false);

        var forbidden = await Handler()
            .Handle(
                new GetResourceRentalPriceConfigurationQuery("resource"),
                CancellationToken.None
            );

        forbidden.IsSuccess.Should().BeFalse();
        forbidden.Error.Type.Should().Be(Core.Application.Common.ErrorType.Forbidden);
        await _resources
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenConfiguredPriceEntryHasInvalidCurrency_FailsExplicitlyWithoutFabricatingSar()
    {
        var offeringId = Guid.NewGuid();
        var bookId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        _rentals
            .GetByResourceIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns([
                new ResourceRentalOffering
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    ResourceId = _resourceId,
                    OfferingId = offeringId,
                    PriceBookId = bookId,
                },
            ]);
        _offerings
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(
                new Offering
                {
                    Id = offeringId,
                    TenantId = _tenantId,
                    CatalogItemId = Guid.NewGuid(),
                    Name = "Corrupted Rate",
                    DefaultCurrencyCode = "USD",
                    Status = OfferingStatus.Published,
                }
            );
        _books
            .GetByIdAsync(bookId, Arg.Any<CancellationToken>())
            .Returns(
                new PriceBook
                {
                    Id = bookId,
                    TenantId = _tenantId,
                    Name = "Standard",
                    Code = "PB-STD",
                    DefaultCurrencyCode = "USD",
                    Status = PriceBookStatus.Active,
                }
            );
        _versions
            .GetByPriceBookIdAsync(bookId, Arg.Any<CancellationToken>())
            .Returns([
                new PriceBookVersion
                {
                    Id = versionId,
                    TenantId = _tenantId,
                    PriceBookId = bookId,
                    VersionNumber = 1,
                    Status = PriceBookVersionStatus.Published,
                    EffectiveFromUtc = new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc),
                },
            ]);
        _entries
            .GetByVersionAndOfferingAsync(versionId, offeringId, Arg.Any<CancellationToken>())
            .Returns(
                new PriceEntry
                {
                    Id = Guid.NewGuid(),
                    TenantId = _tenantId,
                    PriceBookVersionId = versionId,
                    OfferingId = offeringId,
                    UnitPrice = 150m,
                    CurrencyCode = "  ",
                }
            );

        var result = await Handler()
            .Handle(
                new GetResourceRentalPriceConfigurationQuery("resource"),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(Core.Application.Common.ErrorType.Failure);
    }

    [Fact]
    public async Task Handle_WhenResourceReaderAdapterIsUnavailable_ReturnsServiceUnavailableInsteadOfUnconfiguredOrNotFound()
    {
        var handlerWithoutReader = new GetResourceRentalPriceConfigurationQueryHandler(
            _rentals,
            _offerings,
            _books,
            _versions,
            _entries,
            new CatalogPricingOperationalScopeGuard(_currentUser, _profiles, _scopeResolver),
            _currentUser,
            _ids,
            _localizer,
            resources: null
        );

        var result = await handlerWithoutReader.Handle(
            new GetResourceRentalPriceConfigurationQuery("resource"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(Core.Application.Common.ErrorType.ServiceUnavailable);
    }

    [Fact]
    public async Task Handle_WhenUpstreamResourceReaderFails_PropagatesTypedFailureWithoutCoercingToZero()
    {
        _resources
            .GetByIdAsync(_tenantId, _resourceId, Arg.Any<CancellationToken>())
            .Returns(
                Core.Application.Common.Error.ServiceUnavailable(
                    "ServiceUnavailable",
                    "Venue store unreachable."
                )
            );

        var result = await Handler()
            .Handle(
                new GetResourceRentalPriceConfigurationQuery("resource"),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(Core.Application.Common.ErrorType.ServiceUnavailable);
    }

    [Fact]
    public async Task Handle_WhenResourceIsOutsideOperationalScope_ReturnsNotFoundWithoutReadingCommercialData()
    {
        _scopeResolver
            .CanAccessAsync(
                _tenantId,
                Arg.Any<OperationalScopeTarget>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var result = await Handler()
            .Handle(
                new GetResourceRentalPriceConfigurationQuery("resource"),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        await _rentals
            .DidNotReceive()
            .GetByResourceIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    private GetResourceRentalPriceConfigurationQueryHandler Handler() =>
        new(
            _rentals,
            _offerings,
            _books,
            _versions,
            _entries,
            _resources,
            new CatalogPricingOperationalScopeGuard(_currentUser, _profiles, _scopeResolver),
            _currentUser,
            _ids,
            _localizer
        );
}
