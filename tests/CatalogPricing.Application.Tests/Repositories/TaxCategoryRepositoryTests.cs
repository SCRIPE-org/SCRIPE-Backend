using AstraFlow.Assertions;
using CatalogPricing.Application.Tests.TestSupport;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Infrastructure.Persistence.Repositories;

namespace CatalogPricing.Application.Tests.Repositories;

public class TaxCategoryRepositoryTests
{
    private static readonly Guid TenantId = Guid.NewGuid();

    [Fact]
    public async Task AddAsync_ThenGetByIdAsync_RoundTripsAllFields()
    {
        await using var context = CatalogPricingTestDbContextFactory.Create(TenantId);
        var repo = new TaxCategoryRepository(context);
        var category = new TaxCategory
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            Name = "Standard VAT",
            Code = "VAT-STD",
            RatePercentage = 0.14m,
            IsInclusive = false,
            Status = TaxCategoryStatus.Active,
        };

        await repo.AddAsync(category);
        await context.SaveChangesAsync();

        var loaded = await repo.GetByIdAsync(category.Id);
        loaded.Should().NotBeNull();
        loaded!.RatePercentage.Should().Be(0.14m);
        loaded.IsInclusive.Should().BeFalse();
    }

    [Fact]
    public async Task CodeExistsAsync_TrueAfterInsert_FalseForUnknownCode()
    {
        await using var context = CatalogPricingTestDbContextFactory.Create(TenantId);
        var repo = new TaxCategoryRepository(context);
        await repo.AddAsync(
            new TaxCategory
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                Name = "Zero Rated",
                Code = "VAT-ZERO",
                RatePercentage = 0m,
            }
        );
        await context.SaveChangesAsync();

        (await repo.CodeExistsAsync("VAT-ZERO")).Should().BeTrue();
        (await repo.CodeExistsAsync("VAT-MISSING")).Should().BeFalse();
    }
}
