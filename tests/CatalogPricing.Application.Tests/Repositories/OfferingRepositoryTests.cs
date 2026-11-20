using AstraFlow.Assertions;
using CatalogPricing.Application.Tests.TestSupport;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Infrastructure.Persistence.Repositories;

namespace CatalogPricing.Application.Tests.Repositories;

public class OfferingRepositoryTests
{
    private static readonly Guid TenantId = Guid.NewGuid();

    [Fact]
    public async Task AddAsync_ThenGetByIdAsync_RoundTripsAllFields()
    {
        await using var context = CatalogPricingTestDbContextFactory.Create(TenantId);
        var catalogItemId = Guid.NewGuid();
        var repo = new OfferingRepository(context);
        var offering = new Offering
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            CatalogItemId = catalogItemId,
            Name = "Standard Hourly Rental",
            Status = OfferingStatus.Draft,
            DefaultCurrencyCode = "USD",
            PricingUnit = PricingUnit.PerHour,
        };

        await repo.AddAsync(offering);
        await context.SaveChangesAsync();

        var loaded = await repo.GetByIdAsync(offering.Id);
        loaded.Should().NotBeNull();
        loaded!.CatalogItemId.Should().Be(catalogItemId);
        loaded.DefaultCurrencyCode.Should().Be("USD");
        loaded.PricingUnit.Should().Be(PricingUnit.PerHour);
        loaded.PublishedAtUtc.Should().BeNull();
    }

    [Fact]
    public async Task Publishing_SetsStatusAndPublishedAtUtc_ValidationPath()
    {
        await using var context = CatalogPricingTestDbContextFactory.Create(TenantId);
        var repo = new OfferingRepository(context);
        var offering = new Offering
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            CatalogItemId = Guid.NewGuid(),
            Name = "Offering",
            Status = OfferingStatus.Draft,
            DefaultCurrencyCode = "USD",
        };
        await repo.AddAsync(offering);
        await context.SaveChangesAsync();

        offering.Status = OfferingStatus.Published;
        offering.PublishedAtUtc = new DateTime(2026, 8, 8, 0, 0, 0, DateTimeKind.Utc);
        repo.Update(offering);
        await context.SaveChangesAsync();

        var reloaded = await repo.GetByIdAsync(offering.Id);
        reloaded!.Status.Should().Be(OfferingStatus.Published);
        reloaded.PublishedAtUtc.Should().Be(new DateTime(2026, 8, 8, 0, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public async Task GetByCatalogItemIdAsync_ReturnsOnlyOfferingsForThatCatalogItem()
    {
        await using var context = CatalogPricingTestDbContextFactory.Create(TenantId);
        var repo = new OfferingRepository(context);
        var itemA = Guid.NewGuid();
        var itemB = Guid.NewGuid();

        await repo.AddAsync(
            new Offering
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                CatalogItemId = itemA,
                Name = "A1",
                DefaultCurrencyCode = "USD",
            }
        );
        await repo.AddAsync(
            new Offering
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                CatalogItemId = itemA,
                Name = "A2",
                DefaultCurrencyCode = "USD",
            }
        );
        await repo.AddAsync(
            new Offering
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                CatalogItemId = itemB,
                Name = "B1",
                DefaultCurrencyCode = "USD",
            }
        );
        await context.SaveChangesAsync();

        var results = await repo.GetByCatalogItemIdAsync(itemA);

        results.Should().HaveCount(2);
        results.Should().OnlyContain(o => o.CatalogItemId == itemA);
    }
}
