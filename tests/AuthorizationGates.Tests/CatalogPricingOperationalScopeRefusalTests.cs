using AstraFlow.Assertions;
using CatalogPricing.Application.Authorization;
using CatalogPricing.Application.Commands;
using CatalogPricing.Application.Queries;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

/// <summary>
/// Refusal coverage for sovereign CatalogPricing handlers added or broadened for standalone
/// multi-branch commercial independence (PBAC permission checks, cross-branch denial, and
/// fail-closed null-scope refusal without Tenant-wide grants).
/// </summary>
public sealed class CatalogPricingOperationalScopeRefusalTests
{
    private const string PublishOfferingPermission = "catalog-pricing.publish-offering.manage";
    private const string ViewCommercialsPermission = "catalog-pricing.view-commercials.view";
    private const string CalculateQuotePermission = "catalog-pricing.calculate-quote.view";

    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid BranchA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid BranchB = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private readonly PassthroughLocalizer _l = new();
    private readonly FakeIdEncryptionService _enc = new();

    [Fact]
    [AuthorizationRefusal(
        typeof(CreateOfferingCommandHandler),
        "catalog-pricing.publish-offering.manage gates offering creation; branch scope fail-closed"
    )]
    public async Task CreateOffering_ShouldRefuse_WithoutPermission_AndOnUnauthorizedBranch()
    {
        var noPermCaller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(ViewCommercialsPermission);
        var noPermResult = await BuildCreateOfferingHandler(noPermCaller)
            .Handle(
                new CreateOfferingCommand(
                    null,
                    "VIP Pass",
                    null,
                    "USD",
                    "Flat",
                    _enc.Encrypt(BranchA)
                ),
                CancellationToken.None
            );
        noPermResult.IsSuccess.Should().BeFalse();
        noPermResult.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var wrongBranchCaller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(PublishOfferingPermission);
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope
            .CanAccessBranchAsync(TenantA, BranchB, ct: Arg.Any<CancellationToken>())
            .Returns(false);

        var wrongBranchResult = await BuildCreateOfferingHandler(wrongBranchCaller, scope)
            .Handle(
                new CreateOfferingCommand(
                    null,
                    "VIP Pass",
                    null,
                    "USD",
                    "Flat",
                    _enc.Encrypt(BranchB)
                ),
                CancellationToken.None
            );
        wrongBranchResult.IsSuccess.Should().BeFalse();
        wrongBranchResult.Error.Code.Should().Be(ErrorCodes.NotFound);

        var siteB = Guid.NewGuid();
        scope
            .CanAccessBranchAsync(TenantA, BranchA, ct: Arg.Any<CancellationToken>())
            .Returns(true);
        scope
            .GetAccessibleSiteIdsAsync(
                TenantA,
                Arg.Any<IReadOnlyCollection<OperationalScopeTarget>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Array.Empty<Guid>());
        var crossSiteResult = await BuildCreateOfferingHandler(wrongBranchCaller, scope)
            .Handle(
                new CreateOfferingCommand(
                    null,
                    "VIP Pass",
                    null,
                    "USD",
                    "Flat",
                    _enc.Encrypt(BranchA),
                    _enc.Encrypt(siteB)
                ),
                CancellationToken.None
            );
        crossSiteResult.IsSuccess.Should().BeFalse();
        crossSiteResult.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(PublishOfferingCommandHandler),
        "catalog-pricing.publish-offering.manage gates publishing; cross-branch offerings fail closed"
    )]
    public async Task PublishOffering_ShouldRefuse_WithoutPermission_AndOnCrossBranchOffering()
    {
        var offeringId = Guid.NewGuid();
        var offerings = Substitute.For<IOfferingRepository>();
        offerings
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(
                new Offering
                {
                    Id = offeringId,
                    TenantId = TenantA,
                    BranchId = BranchB,
                    Name = "Course",
                    DefaultCurrencyCode = "USD",
                    Status = OfferingStatus.Draft,
                }
            );

        var noPermCaller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(ViewCommercialsPermission);
        var noPermResult = await BuildPublishOfferingHandler(noPermCaller, offerings)
            .Handle(new PublishOfferingCommand(_enc.Encrypt(offeringId)), CancellationToken.None);
        noPermResult.IsSuccess.Should().BeFalse();
        noPermResult.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var permCaller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(PublishOfferingPermission);
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope
            .CanAccessBranchAsync(TenantA, BranchB, ct: Arg.Any<CancellationToken>())
            .Returns(false);

        var crossBranchResult = await BuildPublishOfferingHandler(permCaller, offerings, scope)
            .Handle(new PublishOfferingCommand(_enc.Encrypt(offeringId)), CancellationToken.None);
        crossBranchResult.IsSuccess.Should().BeFalse();
        crossBranchResult.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetOfferingsQueryHandler),
        "catalog-pricing.view-commercials.view and branch filter scope listing offerings"
    )]
    public async Task GetOfferings_ShouldRefuse_WithoutPermission_AndOnUnauthorizedBranchFilter()
    {
        var noPermCaller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(CalculateQuotePermission);
        var noPermResult = await BuildGetOfferingsHandler(noPermCaller)
            .Handle(new GetOfferingsQuery(), CancellationToken.None);
        noPermResult.IsSuccess.Should().BeFalse();
        noPermResult.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var branchDeniedCaller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(ViewCommercialsPermission);
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope
            .CanAccessBranchAsync(TenantA, BranchB, ct: Arg.Any<CancellationToken>())
            .Returns(false);

        var branchDeniedResult = await BuildGetOfferingsHandler(branchDeniedCaller, scope)
            .Handle(new GetOfferingsQuery(BranchId: _enc.Encrypt(BranchB)), CancellationToken.None);
        branchDeniedResult.IsSuccess.Should().BeFalse();
        branchDeniedResult.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetOfferingByIdQueryHandler),
        "catalog-pricing.view-commercials.view and null-scope fail-closed gate reading one offering"
    )]
    public async Task GetOfferingById_ShouldRefuse_WithoutPermission_AndOnUnscopedOfferingWithoutTenantWide()
    {
        var offeringId = Guid.NewGuid();
        var offerings = Substitute.For<IOfferingRepository>();
        offerings
            .GetByIdAsync(offeringId, Arg.Any<CancellationToken>())
            .Returns(
                new Offering
                {
                    Id = offeringId,
                    TenantId = TenantA,
                    BranchId = null,
                    Name = "Tenant Catalog",
                    DefaultCurrencyCode = "USD",
                }
            );

        var noPermCaller = FakeCurrentUser.Authenticated().ForTenant(TenantA).WithPermissions();
        var noPermResult = await BuildGetOfferingByIdHandler(noPermCaller, offerings)
            .Handle(new GetOfferingByIdQuery(_enc.Encrypt(offeringId)), CancellationToken.None);
        noPermResult.IsSuccess.Should().BeFalse();
        noPermResult.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var limitedCaller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(ViewCommercialsPermission);
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope.HasTenantWideScopeAsync(TenantA, ct: Arg.Any<CancellationToken>()).Returns(false);

        var nullScopeResult = await BuildGetOfferingByIdHandler(limitedCaller, offerings, scope)
            .Handle(new GetOfferingByIdQuery(_enc.Encrypt(offeringId)), CancellationToken.None);
        nullScopeResult.IsSuccess.Should().BeFalse();
        nullScopeResult.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetPriceQuotesQueryHandler),
        "catalog-pricing.calculate-quote.view and branch filter scope listing quotes"
    )]
    public async Task GetPriceQuotes_ShouldRefuse_WithoutPermission_AndOnUnauthorizedBranchFilter()
    {
        var noPermCaller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(ViewCommercialsPermission);
        var noPermResult = await BuildGetPriceQuotesHandler(noPermCaller)
            .Handle(new GetPriceQuotesQuery(), CancellationToken.None);
        noPermResult.IsSuccess.Should().BeFalse();
        noPermResult.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var branchDeniedCaller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(CalculateQuotePermission);
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope
            .CanAccessBranchAsync(TenantA, BranchB, ct: Arg.Any<CancellationToken>())
            .Returns(false);

        var branchDeniedResult = await BuildGetPriceQuotesHandler(branchDeniedCaller, scope)
            .Handle(
                new GetPriceQuotesQuery(BranchId: _enc.Encrypt(BranchB)),
                CancellationToken.None
            );
        branchDeniedResult.IsSuccess.Should().BeFalse();
        branchDeniedResult.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(GetPriceQuoteByIdQueryHandler),
        "catalog-pricing.calculate-quote.view and cross-branch scope gate reading a price quote"
    )]
    public async Task GetPriceQuoteById_ShouldRefuse_WithoutPermission_AndOnCrossBranchQuote()
    {
        var quoteId = Guid.NewGuid();
        var quotes = Substitute.For<IPriceQuoteRepository>();
        quotes
            .GetByIdAsync(quoteId, Arg.Any<CancellationToken>())
            .Returns(
                new PriceQuote
                {
                    Id = quoteId,
                    TenantId = TenantA,
                    BranchId = BranchB,
                    QuoteNumber = "QTE-99",
                    CurrencyCode = "USD",
                }
            );

        var noPermCaller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(ViewCommercialsPermission);
        var noPermResult = await BuildGetPriceQuoteByIdHandler(noPermCaller, quotes)
            .Handle(new GetPriceQuoteByIdQuery(_enc.Encrypt(quoteId)), CancellationToken.None);
        noPermResult.IsSuccess.Should().BeFalse();
        noPermResult.Error.Code.Should().Be(ErrorCodes.Forbidden);

        var crossBranchCaller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions(CalculateQuotePermission);
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope
            .CanAccessBranchAsync(TenantA, BranchB, ct: Arg.Any<CancellationToken>())
            .Returns(false);

        var crossBranchResult = await BuildGetPriceQuoteByIdHandler(
                crossBranchCaller,
                quotes,
                scope
            )
            .Handle(new GetPriceQuoteByIdQuery(_enc.Encrypt(quoteId)), CancellationToken.None);
        crossBranchResult.IsSuccess.Should().BeFalse();
        crossBranchResult.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    private CreateOfferingCommandHandler BuildCreateOfferingHandler(
        ICurrentUser caller,
        IOperationalScopeAccessResolver? scope = null
    )
    {
        var branches = Substitute.For<IBranchReader>();
        branches
            .GetByIdAsync(TenantA, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(c =>
                Result<BranchSummary>.Success(
                    new BranchSummary(c.ArgAt<Guid>(1), TenantA, "Branch", null, true)
                )
            );
        var sites = Substitute.For<ISiteReader>();
        sites
            .GetByIdAsync(TenantA, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(c =>
                Result<SiteSummary>.Success(
                    new SiteSummary(c.ArgAt<Guid>(1), TenantA, "Site", null)
                )
            );
        return new(
            Substitute.For<ICatalogItemRepository>(),
            Substitute.For<IOfferingRepository>(),
            Substitute.For<IPriceBookRepository>(),
            Substitute.For<IPriceBookVersionRepository>(),
            Substitute.For<IPriceEntryRepository>(),
            Substitute.For<ITaxCategoryRepository>(),
            new CatalogPricingOperationalScopeGuard(
                caller,
                scope ?? Substitute.For<IOperationalScopeAccessResolver>()
            ),
            Substitute.For<CatalogPricing.Application.Abstractions.ICatalogPricingUnitOfWork>(),
            caller,
            _enc,
            Substitute.For<IDateTimeProvider>(),
            _l,
            NullLogger<CreateOfferingCommandHandler>.Instance,
            branches,
            sites
        );
    }

    private PublishOfferingCommandHandler BuildPublishOfferingHandler(
        ICurrentUser caller,
        IOfferingRepository offerings,
        IOperationalScopeAccessResolver? scope = null
    ) =>
        new(
            offerings,
            Substitute.For<IResourceRentalOfferingRepository>(),
            Substitute.For<IPriceEntryRepository>(),
            new CatalogPricingOperationalScopeGuard(
                caller,
                scope ?? Substitute.For<IOperationalScopeAccessResolver>()
            ),
            Substitute.For<CatalogPricing.Application.Abstractions.ICatalogPricingUnitOfWork>(),
            caller,
            _enc,
            Substitute.For<IDateTimeProvider>(),
            _l
        );

    private GetOfferingsQueryHandler BuildGetOfferingsHandler(
        ICurrentUser caller,
        IOperationalScopeAccessResolver? scope = null
    ) =>
        new(
            Substitute.For<IOfferingRepository>(),
            Substitute.For<IResourceRentalOfferingRepository>(),
            Substitute.For<IPriceEntryRepository>(),
            new CatalogPricingOperationalScopeGuard(
                caller,
                scope ?? Substitute.For<IOperationalScopeAccessResolver>()
            ),
            caller,
            _enc,
            Substitute.For<IDateTimeProvider>(),
            _l
        );

    private GetOfferingByIdQueryHandler BuildGetOfferingByIdHandler(
        ICurrentUser caller,
        IOfferingRepository offerings,
        IOperationalScopeAccessResolver? scope = null
    ) =>
        new(
            offerings,
            Substitute.For<IResourceRentalOfferingRepository>(),
            Substitute.For<IPriceEntryRepository>(),
            new CatalogPricingOperationalScopeGuard(
                caller,
                scope ?? Substitute.For<IOperationalScopeAccessResolver>()
            ),
            caller,
            _enc,
            Substitute.For<IDateTimeProvider>(),
            _l
        );

    private GetPriceQuotesQueryHandler BuildGetPriceQuotesHandler(
        ICurrentUser caller,
        IOperationalScopeAccessResolver? scope = null
    ) =>
        new(
            Substitute.For<IPriceQuoteRepository>(),
            new CatalogPricingOperationalScopeGuard(
                caller,
                scope ?? Substitute.For<IOperationalScopeAccessResolver>()
            ),
            caller,
            _enc,
            _l
        );

    private GetPriceQuoteByIdQueryHandler BuildGetPriceQuoteByIdHandler(
        ICurrentUser caller,
        IPriceQuoteRepository quotes,
        IOperationalScopeAccessResolver? scope = null
    ) =>
        new(
            quotes,
            Substitute.For<IPriceQuoteLineRepository>(),
            new CatalogPricingOperationalScopeGuard(
                caller,
                scope ?? Substitute.For<IOperationalScopeAccessResolver>()
            ),
            caller,
            _enc,
            _l
        );
}
