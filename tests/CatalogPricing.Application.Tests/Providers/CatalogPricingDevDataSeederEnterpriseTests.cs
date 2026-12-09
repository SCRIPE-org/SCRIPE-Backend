using CatalogPricing.Domain.Entities;
using CatalogPricing.Infrastructure.Persistence;
using CatalogPricing.Infrastructure.Persistence.Seeding;
using Core.Infrastructure.Architecture;
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CatalogPricing.Application.Tests.Providers;

public sealed class CatalogPricingDevDataSeederEnterpriseTests
{
    [Fact]
    public async Task SeedDevAsync_SeedsGenericNonVenueEnterpriseOfferingsIdempotently()
    {
        var dbName = $"CatalogEnterpriseSeed_{Guid.NewGuid():N}";
        var options = new DbContextOptionsBuilder<SqlServerCatalogPricingDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<CatalogPricingDbContext>(_ => new SqlServerCatalogPricingDbContext(
            options,
            new DatabaseOptions()
        ));

        await using var sp = services.BuildServiceProvider();
        var seeder = new CatalogPricingDevDataSeeder();

        await seeder.SeedDevAsync(sp);
        await seeder.SeedDevAsync(sp);

        await using var verifyCtx = new SqlServerCatalogPricingDbContext(
            options,
            new DatabaseOptions()
        );
        var tenantId = DevSeedConstants.AhlyTenantId;

        var books = await verifyCtx
            .PriceBooks.IgnoreQueryFilters()
            .Where(b => b.TenantId == tenantId && b.Code == "PB-AHLY-ENT")
            .ToListAsync();
        books.Should().HaveCount(1);

        var items = await verifyCtx
            .CatalogItems.IgnoreQueryFilters()
            .Where(i =>
                i.TenantId == tenantId
                && (i.Code == "CAT-AHLY-COACH-PASS" || i.Code == "CAT-AHLY-CORP-SEMINAR")
            )
            .ToListAsync();
        items.Should().HaveCount(2);

        var itemIds = items.Select(i => i.Id).ToArray();
        var offerings = await verifyCtx
            .Offerings.IgnoreQueryFilters()
            .Where(o => o.TenantId == tenantId && itemIds.Contains(o.CatalogItemId))
            .ToListAsync();
        offerings.Should().HaveCount(2);
        offerings
            .Should()
            .OnlyContain(o =>
                o.Status == OfferingStatus.Published
                && o.BranchId == DevSeedConstants.AhlyMainBranchId
                && o.SiteId == DevSeedConstants.AhlyMainSiteId
                && o.DepartmentId.HasValue
            );

        var offeringIds = offerings.Select(o => o.Id).ToArray();
        var rentals = await verifyCtx
            .ResourceRentalOfferings.IgnoreQueryFilters()
            .Where(r => offeringIds.Contains(r.OfferingId))
            .ToListAsync();
        rentals.Should().BeEmpty();

        var prices = await verifyCtx
            .PriceEntries.IgnoreQueryFilters()
            .Where(p => p.TenantId == tenantId && offeringIds.Contains(p.OfferingId))
            .ToListAsync();
        prices.Should().HaveCount(2);
        prices.Select(p => p.UnitPrice).Should().Contain(2400.00m);
        prices.Select(p => p.UnitPrice).Should().Contain(1850.00m);
    }
}
