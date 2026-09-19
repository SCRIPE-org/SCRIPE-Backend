using CatalogPricing.Application.Tests.TestSupport;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Infrastructure.Persistence.Repositories;
using AwesomeAssertions;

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

        await repo.AddAsync(new ResourceRentalOffering
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            OfferingId = offeringId,
            ResourceId = resourceId,
            MinDurationMinutes = 30,
            MaxDurationMinutes = 180,
            IncrementMinutes = 30,
        });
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

        await repo.AddAsync(new ResourceRentalOffering { Id = Guid.NewGuid(), TenantId = TenantId, OfferingId = Guid.NewGuid(), ResourceId = sharedResourceId });
        await repo.AddAsync(new ResourceRentalOffering { Id = Guid.NewGuid(), TenantId = TenantId, OfferingId = Guid.NewGuid(), ResourceId = Guid.NewGuid() });
        await context.SaveChangesAsync();

        var results = await repo.GetByResourceIdAsync(sharedResourceId);

        results.Should().ContainSingle(r => r.ResourceId == sharedResourceId);
    }
}
