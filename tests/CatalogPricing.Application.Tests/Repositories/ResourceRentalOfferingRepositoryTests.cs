using AstraFlow.Assertions;
using CatalogPricing.Application.Tests.TestSupport;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Infrastructure.Persistence.Repositories;

namespace CatalogPricing.Application.Tests.Repositories;

public class ResourceRentalOfferingRepositoryTests
{
    private static readonly Guid TenantId = Guid.NewGuid();

    [Fact]
    public async Task AddAsync_ThenGetByOfferingIdAsync_FindsTheSpecialization()
    {
        await using var context = CatalogPricingTestDbContextFactory.Create(TenantId);
        var repo = new ResourceRentalOfferingRepository(context);
        var offeringId = Guid.NewGuid();
        var resourceId = Guid.NewGuid();

        await repo.AddAsync(
            new ResourceRentalOffering
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                OfferingId = offeringId,
                ResourceId = resourceId,
                MinDurationMinutes = 30,
                MaxDurationMinutes = 180,
                IncrementMinutes = 30,
            }
        );
        await context.SaveChangesAsync();

        var found = await repo.GetByOfferingIdAsync(offeringId);
        found.Should().NotBeNull();
        found!.ResourceId.Should().Be(resourceId);
        found.MinDurationMinutes.Should().Be(30);
        found.IncrementMinutes.Should().Be(30);
    }

    [Fact]
    public async Task GetByOfferingIdAsync_NoRentalSpecialization_ReturnsNull()
    {
        await using var context = CatalogPricingTestDbContextFactory.Create(TenantId);
        var repo = new ResourceRentalOfferingRepository(context);

        (await repo.GetByOfferingIdAsync(Guid.NewGuid())).Should().BeNull();
    }

    [Fact]
    public async Task GetByResourceIdAsync_FindsAllOfferingsAgainstTheCrossModuleResource()
    {
        await using var context = CatalogPricingTestDbContextFactory.Create(TenantId);
        var repo = new ResourceRentalOfferingRepository(context);
        var sharedResourceId = Guid.NewGuid();

        await repo.AddAsync(
            new ResourceRentalOffering
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                OfferingId = Guid.NewGuid(),
                ResourceId = sharedResourceId,
            }
        );
        await repo.AddAsync(
            new ResourceRentalOffering
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                OfferingId = Guid.NewGuid(),
                ResourceId = Guid.NewGuid(),
            }
        );
        await context.SaveChangesAsync();

        var results = await repo.GetByResourceIdAsync(sharedResourceId);

        results.Should().ContainSingle(r => r.ResourceId == sharedResourceId);
    }

    [Fact]
    public async Task GetByResourceIdForUpdateAsync_TracksThePersistedVersionForOptimisticConcurrency()
    {
        await using var context = CatalogPricingTestDbContextFactory.Create(TenantId);
        var repo = new ResourceRentalOfferingRepository(context);
        var resourceId = Guid.NewGuid();
        var rental = new ResourceRentalOffering
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            OfferingId = Guid.NewGuid(),
            ResourceId = resourceId,
            PriceBookId = Guid.NewGuid(),
            Version = 1,
        };
        await repo.AddAsync(rental);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var found = await repo.GetByResourceIdForUpdateAsync(resourceId);

        found.Should().ContainSingle();
        context
            .Entry(found[0])
            .State.Should()
            .Be(Microsoft.EntityFrameworkCore.EntityState.Unchanged);
        context.Entry(found[0]).Property(item => item.Version).OriginalValue.Should().Be(1);

        found[0].Version++;

        context
            .Entry(found[0])
            .Property(item => item.Version)
            .OriginalValue.Should()
            .Be(
                1,
                "the database predicate must compare against the persisted version, not the incremented value"
            );
    }
}
