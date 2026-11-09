using AwesomeAssertions;
using CatalogPricing.Application.Tests.TestSupport;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Infrastructure.Persistence.Repositories;

namespace CatalogPricing.Application.Tests.Repositories;

/// <summary>
/// Proves <c>BaseDbContext.ApplyTenantFilters</c>'s ambient query filter (wired for every entity in
/// <c>CatalogPricingDbContext.OnModelCreating</c>) actually excludes another tenant's rows at the
/// EF query level -- not merely "the object was never in this instance's change tracker". Each test
/// writes under one tenant's <c>ICurrentUser</c> context and re-reads through a SEPARATE context
/// instance pointed at the same underlying in-memory database, scoped to a different tenant. This
/// is CO-01's own carryover-defect class (a prior wave shipped entities invisible to the tenant
/// filter because <c>TenantId</c> was missing) -- these tests are the regression guard for
/// CatalogPricing specifically.
/// </summary>
public class TenantIsolationTests
{
    [Fact]
    public async Task CatalogItem_CreatedUnderTenantA_IsInvisibleToTenantB_ButVisibleToTenantA()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var itemId = Guid.NewGuid();

        await using (
            var writerContext = CatalogPricingTestDbContextFactory.CreateForExistingDatabase(
                dbName,
                tenantA
            )
        )
        {
            var writerRepo = new CatalogItemRepository(writerContext);
            await writerRepo.AddAsync(
                new CatalogItem
                {
                    Id = itemId,
                    TenantId = tenantA,
                    Name = "Tenant A's Item",
                    Code = "TENANT-A-ITEM",
                    Status = CatalogItemStatus.Active,
                }
            );
            await writerContext.SaveChangesAsync();
        }

        await using (
            var tenantBContext = CatalogPricingTestDbContextFactory.CreateForExistingDatabase(
                dbName,
                tenantB
            )
        )
        {
            var tenantBRepo = new CatalogItemRepository(tenantBContext);
            (await tenantBRepo.GetByIdAsync(itemId))
                .Should()
                .BeNull(
                    "the ambient tenant filter must hide another tenant's row, not merely fail to track it"
                );
            (await tenantBRepo.CodeExistsAsync("TENANT-A-ITEM"))
                .Should()
                .BeFalse("a validation lookup must not leak another tenant's code as \"taken\"");
        }

        await using (
            var tenantAContext = CatalogPricingTestDbContextFactory.CreateForExistingDatabase(
                dbName,
                tenantA
            )
        )
        {
            var tenantARepo = new CatalogItemRepository(tenantAContext);
            (await tenantARepo.GetByIdAsync(itemId))
                .Should()
                .NotBeNull("the owning tenant must still see its own row");
        }
    }

    [Fact]
    public async Task PriceQuote_CreatedUnderTenantA_QuoteNumberUniquenessCheck_DoesNotLeakAcrossTenants()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        await using (
            var writerContext = CatalogPricingTestDbContextFactory.CreateForExistingDatabase(
                dbName,
                tenantA
            )
        )
        {
            var writerRepo = new PriceQuoteRepository(writerContext);
            await writerRepo.AddAsync(
                new PriceQuote
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantA,
                    QuoteNumber = "Q-SHARED-NUMBER",
                    OfferingId = Guid.NewGuid(),
                    PartyId = Guid.NewGuid(),
                    Quantity = 1,
                    RequestedStartUtc = DateTime.UtcNow,
                    RequestedEndUtc = DateTime.UtcNow.AddHours(1),
                    CurrencyCode = "USD",
                    Status = PriceQuoteStatus.Active,
                    ExpiresAtUtc = DateTime.UtcNow.AddMinutes(15),
                }
            );
            await writerContext.SaveChangesAsync();
        }

        // The Architecture Map §13.1 uniqueness is (TenantId, QuoteNumber), NOT QuoteNumber alone --
        // tenant B must be free to use the identical human-readable quote number.
        await using var tenantBContext =
            CatalogPricingTestDbContextFactory.CreateForExistingDatabase(dbName, tenantB);
        var tenantBRepo = new PriceQuoteRepository(tenantBContext);

        (await tenantBRepo.QuoteNumberExistsAsync("Q-SHARED-NUMBER")).Should().BeFalse();
    }

    [Fact]
    public async Task Offering_CreatedUnderTenantA_IsInvisibleInTenantB_CatalogItemQuery()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var catalogItemId = Guid.NewGuid();

        await using (
            var writerContext = CatalogPricingTestDbContextFactory.CreateForExistingDatabase(
                dbName,
                tenantA
            )
        )
        {
            var writerRepo = new OfferingRepository(writerContext);
            await writerRepo.AddAsync(
                new Offering
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantA,
                    CatalogItemId = catalogItemId,
                    Name = "Tenant A Offering",
                    DefaultCurrencyCode = "USD",
                }
            );
            await writerContext.SaveChangesAsync();
        }

        await using var tenantBContext =
            CatalogPricingTestDbContextFactory.CreateForExistingDatabase(dbName, tenantB);
        var tenantBRepo = new OfferingRepository(tenantBContext);

        (await tenantBRepo.GetByCatalogItemIdAsync(catalogItemId)).Should().BeEmpty();
    }
}
