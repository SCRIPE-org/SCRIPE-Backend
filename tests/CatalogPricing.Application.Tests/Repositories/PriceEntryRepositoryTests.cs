using AstraFlow.Assertions;
using CatalogPricing.Application.Tests.TestSupport;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Infrastructure.Persistence.Repositories;

namespace CatalogPricing.Application.Tests.Repositories;

public class PriceEntryRepositoryTests
{
    private static readonly Guid TenantId = Guid.NewGuid();

    [Fact]
    public async Task AddAsync_ThenGetByIdAsync_RoundTripsAllFields()
    {
        await using var context = CatalogPricingTestDbContextFactory.Create(TenantId);
        var repo = new PriceEntryRepository(context);
        var versionId = Guid.NewGuid();
        var offeringId = Guid.NewGuid();
        var entry = new PriceEntry
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            PriceBookVersionId = versionId,
            OfferingId = offeringId,
            Priority = 10,
            UnitPrice = 45.50m,
            CurrencyCode = "USD",
        };

        await repo.AddAsync(entry);
        await context.SaveChangesAsync();

        var loaded = await repo.GetByIdAsync(entry.Id);
        loaded.Should().NotBeNull();
        loaded!.UnitPrice.Should().Be(45.50m);
        loaded.Priority.Should().Be(10);
    }

    [Fact]
    public async Task GetByVersionAndOfferingAsync_ValidationPath_FindsTheOneEntry()
    {
        await using var context = CatalogPricingTestDbContextFactory.Create(TenantId);
        var repo = new PriceEntryRepository(context);
        var versionId = Guid.NewGuid();
        var offeringA = Guid.NewGuid();
        var offeringB = Guid.NewGuid();

        await repo.AddAsync(
            new PriceEntry
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                PriceBookVersionId = versionId,
                OfferingId = offeringA,
                UnitPrice = 10m,
                CurrencyCode = "USD",
            }
        );
        await repo.AddAsync(
            new PriceEntry
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                PriceBookVersionId = versionId,
                OfferingId = offeringB,
                UnitPrice = 20m,
                CurrencyCode = "USD",
            }
        );
        await context.SaveChangesAsync();

        var found = await repo.GetByVersionAndOfferingAsync(versionId, offeringA);
        found.Should().NotBeNull();
        found!.UnitPrice.Should().Be(10m);

        (await repo.GetByVersionAndOfferingAsync(versionId, Guid.NewGuid())).Should().BeNull();
    }

    [Fact]
    public async Task GetByPriceBookVersionIdAsync_ReturnsAllEntriesInThatVersion()
    {
        await using var context = CatalogPricingTestDbContextFactory.Create(TenantId);
        var repo = new PriceEntryRepository(context);
        var versionId = Guid.NewGuid();

        await repo.AddAsync(
            new PriceEntry
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                PriceBookVersionId = versionId,
                OfferingId = Guid.NewGuid(),
                UnitPrice = 10m,
                CurrencyCode = "USD",
            }
        );
        await repo.AddAsync(
            new PriceEntry
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                PriceBookVersionId = versionId,
                OfferingId = Guid.NewGuid(),
                UnitPrice = 20m,
                CurrencyCode = "USD",
            }
        );
        await repo.AddAsync(
            new PriceEntry
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                PriceBookVersionId = Guid.NewGuid(),
                OfferingId = Guid.NewGuid(),
                UnitPrice = 30m,
                CurrencyCode = "USD",
            }
        );
        await context.SaveChangesAsync();

        var results = await repo.GetByPriceBookVersionIdAsync(versionId);

        results.Should().HaveCount(2);
    }
}
