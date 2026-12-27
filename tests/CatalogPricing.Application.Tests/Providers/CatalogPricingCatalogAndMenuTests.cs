using CatalogPricing.Application.Abstractions;
using CatalogPricing.Application.Authorization;
using CatalogPricing.Application.Queries;
using CatalogPricing.Application.Services;
using CatalogPricing.Application.Tests.TestSupport;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using CatalogPricing.Infrastructure.Persistence.Repositories;
using CatalogPricing.Infrastructure.Providers;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Common;
using Core.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace CatalogPricing.Application.Tests.Providers;

public sealed class CatalogPricingCatalogAndMenuTests
{
    [Fact]
    public void CatalogPricingMenuProvider_ExposesSovereignWorkspaceAndThreeRoutes()
    {
        var provider = new CatalogPricingMenuProvider();
        var items = provider.GetMenuItems().SelectMany(g => g.Children ?? []).ToArray();

        Assert.Equal("CatalogPricing", provider.ModuleName);
        Assert.Equal("catalog-pricing", provider.Workspace.Key);
        Assert.Equal(WorkspaceType.Module, provider.Workspace.Type);
        Assert.Equal(WorkspaceContextScope.TenantOnly, provider.Workspace.ContextScope);
        Assert.Equal("CatalogPricing.Enabled", provider.Workspace.FeatureFlag);
        Assert.Equal("/catalog-pricing", provider.Workspace.HomeRoute);
        Assert.Equal(31, provider.Workspace.SortOrder);
        Assert.Contains(items, i => i.Route == "/catalog-pricing");
        Assert.Contains(items, i => i.Route == "/catalog-pricing/offerings");
        Assert.Contains(items, i => i.Route == "/catalog-pricing/quotes");
    }

    [Fact]
    public void CatalogPricingEntityTypeCatalog_RegistersThreeCanonicalKeys()
    {
        var registry = new EntityTypeRegistry();
        new CatalogPricingEntityTypeCatalog().Register(registry);

        Assert.True(registry.IsRegistered(CatalogPricingEntityTypeCatalog.OfferingKey));
        Assert.True(registry.IsRegistered(CatalogPricingEntityTypeCatalog.PriceQuoteKey));
        Assert.True(registry.IsRegistered(CatalogPricingEntityTypeCatalog.PriceSnapshotKey));
        Assert.Equal(
            "CatalogPricing",
            registry.Get(CatalogPricingEntityTypeCatalog.OfferingKey)!.OwningModule
        );
    }

    [Fact]
    public async Task CatalogPricingEntityExistenceChecker_EnforcesTenantSoftDeleteAndScopeFailClosed()
    {
        var tenantId = Guid.NewGuid();
        var branchA = Guid.NewGuid();
        var branchB = Guid.NewGuid();
        var offeringAllowed = new Offering
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            BranchId = branchA,
            Name = "Allowed",
            DefaultCurrencyCode = "USD",
        };
        var offeringForbidden = new Offering
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            BranchId = branchB,
            Name = "Other branch",
            DefaultCurrencyCode = "USD",
        };
        var offeringDeleted = new Offering
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            BranchId = branchA,
            IsDeleted = true,
            Name = "Deleted",
            DefaultCurrencyCode = "USD",
        };

        var offerings = Substitute.For<IOfferingRepository>();
        offerings
            .GetByIdAsync(offeringAllowed.Id, Arg.Any<CancellationToken>())
            .Returns(offeringAllowed);
        offerings
            .GetByIdAsync(offeringForbidden.Id, Arg.Any<CancellationToken>())
            .Returns(offeringForbidden);
        offerings
            .GetByIdAsync(offeringDeleted.Id, Arg.Any<CancellationToken>())
            .Returns(offeringDeleted);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.CanAccessTenant(tenantId).Returns(true);
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope
            .CanAccessBranchAsync(tenantId, branchA, ct: Arg.Any<CancellationToken>())
            .Returns(true);
        scope
            .CanAccessBranchAsync(tenantId, branchB, ct: Arg.Any<CancellationToken>())
            .Returns(false);

        var checker = new CatalogPricingEntityExistenceChecker(
            offerings,
            Substitute.For<IPriceQuoteRepository>(),
            Substitute.For<IPriceSnapshotRepository>(),
            Substitute.For<IResourceRentalOfferingRepository>(),
            new CatalogPricingOperationalScopeGuard(currentUser, scope),
            currentUser
        );

        var found = await checker.ExistsBatchAsync(
            CatalogPricingEntityTypeCatalog.OfferingKey,
            [offeringAllowed.Id, offeringForbidden.Id, offeringDeleted.Id],
            tenantId
        );

        Assert.Equal([offeringAllowed.Id], found.ToArray());
    }

    [Fact]
    public async Task CatalogPricingEntityExistenceChecker_SupportsNullTenantIdForEntityReadAuthorizer_AndBlocksUnauthorizedOrRentalBypass()
    {
        var tenantId = Guid.NewGuid();
        var branchA = Guid.NewGuid();
        var branchB = Guid.NewGuid();
        var rentalOfferingId = Guid.NewGuid();
        var allowedOfferingId = Guid.NewGuid();
        var deniedOfferingId = Guid.NewGuid();
        var quoteResourceId = Guid.NewGuid();
        var rentalProfileId = Guid.NewGuid();

        var offerings = Substitute.For<IOfferingRepository>();
        offerings
            .GetByIdAsync(allowedOfferingId, Arg.Any<CancellationToken>())
            .Returns(
                new Offering
                {
                    Id = allowedOfferingId,
                    TenantId = tenantId,
                    BranchId = branchA,
                    Name = "Branch A Offering",
                    DefaultCurrencyCode = "USD",
                }
            );
        offerings
            .GetByIdAsync(deniedOfferingId, Arg.Any<CancellationToken>())
            .Returns(
                new Offering
                {
                    Id = deniedOfferingId,
                    TenantId = tenantId,
                    BranchId = branchB,
                    Name = "Branch B Offering",
                    DefaultCurrencyCode = "USD",
                }
            );
        offerings
            .GetByIdAsync(rentalOfferingId, Arg.Any<CancellationToken>())
            .Returns(
                new Offering
                {
                    Id = rentalOfferingId,
                    TenantId = tenantId,
                    BranchId = branchA,
                    Name = "Poisoned Rental Offering",
                    DefaultCurrencyCode = "USD",
                }
            );

        var rentals = Substitute.For<IResourceRentalOfferingRepository>();
        rentals
            .GetByOfferingIdAsync(rentalOfferingId, Arg.Any<CancellationToken>())
            .Returns(
                new ResourceRentalOffering
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    OfferingId = rentalOfferingId,
                    ResourceId = quoteResourceId,
                }
            );
        var resources = Substitute.For<ISchedulableResourceReader>();
        resources
            .GetByIdAsync(tenantId, quoteResourceId, Arg.Any<CancellationToken>())
            .Returns(
                new SchedulableResourceSummary(
                    quoteResourceId,
                    tenantId,
                    rentalProfileId,
                    IsPublished: true
                )
            );
        var profiles = Substitute.For<IFacilityResourceProfileReader>();
        profiles
            .GetByIdAsync(tenantId, rentalProfileId, Arg.Any<CancellationToken>())
            .Returns(
                new FacilityResourceProfileSummary(
                    rentalProfileId,
                    tenantId,
                    "Branch B Court",
                    true,
                    true,
                    1,
                    Guid.NewGuid(),
                    Guid.NewGuid()
                )
            );

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.CanAccessTenant(tenantId).Returns(true);
        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope
            .CanAccessBranchAsync(tenantId, branchA, ct: Arg.Any<CancellationToken>())
            .Returns(true);
        scope
            .CanAccessBranchAsync(tenantId, branchB, ct: Arg.Any<CancellationToken>())
            .Returns(false);
        scope
            .CanAccessAsync(
                tenantId,
                Arg.Any<OperationalScopeTarget>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var checker = new CatalogPricingEntityExistenceChecker(
            offerings,
            Substitute.For<IPriceQuoteRepository>(),
            Substitute.For<IPriceSnapshotRepository>(),
            rentals,
            new CatalogPricingOperationalScopeGuard(currentUser, scope, profiles),
            currentUser,
            resources
        );

        Assert.True(
            await checker.ExistsAsync(
                CatalogPricingEntityTypeCatalog.OfferingKey,
                allowedOfferingId,
                tenantId: null
            )
        );
        Assert.False(
            await checker.ExistsAsync(
                CatalogPricingEntityTypeCatalog.OfferingKey,
                deniedOfferingId,
                tenantId: null
            )
        );
        // Offering with allowed BranchA + forbidden Rental(ResourceB) must still fail closed.
        Assert.False(
            await checker.ExistsAsync(
                CatalogPricingEntityTypeCatalog.OfferingKey,
                rentalOfferingId,
                tenantId: null
            )
        );

        currentUser.CanAccessTenant(tenantId).Returns(false);
        Assert.False(
            await checker.ExistsAsync(
                CatalogPricingEntityTypeCatalog.OfferingKey,
                allowedOfferingId,
                tenantId: null
            )
        );
    }

    [Fact]
    public async Task ListQueries_WithConjunctiveScope_ExcludePoisonedMultiCoordinateRows()
    {
        var tenantId = Guid.NewGuid();
        var branchA = Guid.NewGuid();
        var siteB = Guid.NewGuid();
        var facilityB = Guid.NewGuid();
        var profileB = Guid.NewGuid();
        var resourceB = Guid.NewGuid();
        var now = new DateTime(2026, 9, 18, 12, 0, 0, DateTimeKind.Utc);

        await using var db = CatalogPricingTestDbContextFactory.Create(tenantId);
        var offeringRepo = new OfferingRepository(db);
        var quoteRepo = new PriceQuoteRepository(db);
        var rentalRepo = new ResourceRentalOfferingRepository(db);
        var entryRepo = new PriceEntryRepository(db);

        var allowedOffering = new Offering
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            CatalogItemId = Guid.NewGuid(),
            Name = "Pure Branch A",
            DefaultCurrencyCode = "USD",
            BranchId = branchA,
            Status = OfferingStatus.Published,
        };
        var poisonedOffering = new Offering
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            CatalogItemId = Guid.NewGuid(),
            Name = "Branch A + Foreign Site B",
            DefaultCurrencyCode = "USD",
            BranchId = branchA,
            SiteId = siteB,
            Status = OfferingStatus.Published,
        };
        var poisonedRentalOffering = new Offering
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            CatalogItemId = Guid.NewGuid(),
            Name = "Branch A + Foreign Resource B",
            DefaultCurrencyCode = "USD",
            BranchId = branchA,
            Status = OfferingStatus.Published,
        };
        await db.Offerings.AddRangeAsync(allowedOffering, poisonedOffering, poisonedRentalOffering);
        await db.ResourceRentalOfferings.AddAsync(
            new ResourceRentalOffering
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                OfferingId = poisonedRentalOffering.Id,
                ResourceId = resourceB,
            }
        );

        var allowedQuote = new PriceQuote
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            QuoteNumber = "QTE-A",
            OfferingId = allowedOffering.Id,
            ContactId = Guid.NewGuid(),
            CurrencyCode = "USD",
            BranchId = branchA,
            Status = PriceQuoteStatus.Active,
            ExpiresAtUtc = now.AddDays(1),
        };
        var poisonedQuote = new PriceQuote
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            QuoteNumber = "QTE-POISON",
            OfferingId = poisonedRentalOffering.Id,
            SchedulableResourceId = resourceB,
            FacilityResourceProfileId = profileB,
            ContactId = Guid.NewGuid(),
            CurrencyCode = "USD",
            BranchId = branchA,
            Status = PriceQuoteStatus.Active,
            ExpiresAtUtc = now.AddDays(1),
        };
        await db.PriceQuotes.AddRangeAsync(allowedQuote, poisonedQuote);
        await db.SaveChangesAsync();

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.HasPermission("catalog-pricing.view-commercials.view").Returns(true);
        currentUser.HasPermission("catalog-pricing.calculate-quote.view").Returns(true);

        var scope = Substitute.For<IOperationalScopeAccessResolver>();
        scope.HasTenantWideScopeAsync(tenantId, ct: Arg.Any<CancellationToken>()).Returns(false);
        scope
            .GetAccessibleBranchIdsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                ct: Arg.Any<CancellationToken>()
            )
            .Returns([branchA]);
        scope
            .GetAccessibleSiteIdsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<OperationalScopeTarget>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Array.Empty<Guid>());
        scope
            .GetAccessibleResourceIdsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<OperationalScopeTarget>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Array.Empty<Guid>());
        scope
            .CanAccessAsync(
                tenantId,
                Arg.Any<OperationalScopeTarget>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        var resources = Substitute.For<ISchedulableResourceReader>();
        resources
            .GetByIdAsync(tenantId, resourceB, Arg.Any<CancellationToken>())
            .Returns(new SchedulableResourceSummary(resourceB, tenantId, profileB, true));
        var profiles = Substitute.For<IFacilityResourceProfileReader>();
        profiles
            .GetByIdAsync(tenantId, profileB, Arg.Any<CancellationToken>())
            .Returns(
                new FacilityResourceProfileSummary(
                    profileB,
                    tenantId,
                    "Branch B",
                    true,
                    true,
                    1,
                    facilityB,
                    siteB
                )
            );
        profiles
            .GetOperationalScopeTargetsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([new FacilityResourceProfileScopeTarget(profileB, facilityB, siteB)]);

        var ids = Substitute.For<IIdEncryptionService>();
        ids.Encrypt(Arg.Any<Guid>()).Returns(c => c.Arg<Guid>().ToString("N"));
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(now);
        var localizer = Substitute.For<Core.Application.Localization.ILocalizer>();
        localizer[Arg.Any<string>()].Returns("loc");
        var guard = new CatalogPricingOperationalScopeGuard(currentUser, scope, profiles);

        var offeringsResult = await new GetOfferingsQueryHandler(
            offeringRepo,
            rentalRepo,
            entryRepo,
            guard,
            currentUser,
            ids,
            clock,
            localizer,
            resources
        ).Handle(new GetOfferingsQuery(), CancellationToken.None);

        var quotesResult = await new GetPriceQuotesQueryHandler(
            quoteRepo,
            guard,
            currentUser,
            ids,
            localizer,
            resources
        ).Handle(new GetPriceQuotesQuery(), CancellationToken.None);

        Assert.True(offeringsResult.IsSuccess);
        Assert.Equal(1, offeringsResult.Value.TotalCount);
        Assert.Equal(
            allowedOffering.Id.ToString("N"),
            Assert.Single(offeringsResult.Value.Items).Id
        );

        Assert.True(quotesResult.IsSuccess);
        Assert.Equal(1, quotesResult.Value.TotalCount);
        Assert.Equal(allowedQuote.Id.ToString("N"), Assert.Single(quotesResult.Value.Items).Id);
    }

    [Fact]
    public void CatalogPricingApplicationServices_ResolveStandaloneWithoutVenueReaders()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(Substitute.For<IOfferingRepository>());
        services.AddSingleton(Substitute.For<IPriceQuoteRepository>());
        services.AddSingleton(Substitute.For<IPriceQuoteLineRepository>());
        services.AddSingleton(Substitute.For<IPriceSnapshotRepository>());
        services.AddSingleton(Substitute.For<IPriceSnapshotLineRepository>());
        services.AddSingleton(Substitute.For<IResourceRentalOfferingRepository>());
        services.AddSingleton(Substitute.For<ICatalogPricingUnitOfWork>());
        services.AddSingleton(Substitute.For<ICurrentUser>());
        services.AddSingleton(Substitute.For<IOperationalScopeAccessResolver>());
        services.AddSingleton(Substitute.For<Core.Application.Localization.ILocalizer>());
        services.AddCatalogPricingApplication();

        using var provider = services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true }
        );
        using var scope = provider.CreateScope();

        Assert.NotNull(
            scope.ServiceProvider.GetRequiredService<CatalogPricingOperationalScopeGuard>()
        );
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IPriceSnapshotCaptureService>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IPriceSnapshotFinanceReader>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<IEntityExistenceChecker>());
    }
}
