using AstraFlow.Assertions;
using CatalogPricing.Application.Tests.TestSupport;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Infrastructure.Persistence.Repositories;

namespace CatalogPricing.Application.Tests.Repositories;

public class CatalogItemRepositoryTests
{
    private static readonly Guid TenantId = Guid.NewGuid();

    [Fact]
    public async Task AddAsync_ThenGetByIdAsync_RoundTripsAllFields()
    {
        await using var context = CatalogPricingTestDbContextFactory.Create(TenantId);
        var repo = new CatalogItemRepository(context);
        var item = new CatalogItem
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            Name = "5-a-side Football Pitch Rental",
            Code = "PITCH-5ASIDE",
            Description = "Small-sided pitch, floodlit.",
            Category = "Facility Rental",
            Status = CatalogItemStatus.Active,
        };

        await repo.AddAsync(item);
        await context.SaveChangesAsync();

        var loaded = await repo.GetByIdAsync(item.Id);
        loaded.Should().NotBeNull();
        loaded!.Name.Should().Be("5-a-side Football Pitch Rental");
        loaded.Code.Should().Be("PITCH-5ASIDE");
        loaded.Category.Should().Be("Facility Rental");
        loaded.Status.Should().Be(CatalogItemStatus.Active);
    }

    [Fact]
    public async Task CodeExistsAsync_TrueAfterInsert_FalseForUnknownCode()
    {
        await using var context = CatalogPricingTestDbContextFactory.Create(TenantId);
        var repo = new CatalogItemRepository(context);
        await repo.AddAsync(
            new CatalogItem
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                Name = "Court Rental",
                Code = "COURT-STD",
                Status = CatalogItemStatus.Active,
            }
        );
        await context.SaveChangesAsync();

        (await repo.CodeExistsAsync("COURT-STD")).Should().BeTrue();
        (await repo.CodeExistsAsync("NO-SUCH-CODE")).Should().BeFalse();
    }

    [Fact]
    public async Task GetByIdAsync_SoftDeletedItem_IsNotReturned()
    {
        await using var context = CatalogPricingTestDbContextFactory.Create(TenantId);
        var repo = new CatalogItemRepository(context);
        var item = new CatalogItem
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            Name = "Retired Item",
            Code = "RETIRED-1",
            Status = CatalogItemStatus.Retired,
        };
        await repo.AddAsync(item);
        await context.SaveChangesAsync();

        repo.Delete(item);
        await context.SaveChangesAsync();

        // Repository.Delete is a soft delete (BaseDbContext.HandleAuditableEntities downgrades the
        // EF Remove to Modified + IsDeleted=true) -- GetByIdAsync must not return it afterward.
        (await repo.GetByIdAsync(item.Id))
            .Should()
            .BeNull();
    }
}
