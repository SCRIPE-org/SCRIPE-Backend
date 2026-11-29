using AstraFlow.Assertions;
using CatalogPricing.Application.Tests.TestSupport;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Infrastructure.Persistence.Repositories;

namespace CatalogPricing.Application.Tests.Repositories;

public class PriceBookRepositoryTests
{
    private static readonly Guid TenantId = Guid.NewGuid();

    [Fact]
    public async Task AddAsync_ThenGetByIdAsync_RoundTripsAllFields()
    {
        await using var context = CatalogPricingTestDbContextFactory.Create(TenantId);
        var repo = new PriceBookRepository(context);
        var book = new PriceBook
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            Name = "Standard 2026",
            Code = "STD-2026",
            DefaultCurrencyCode = "USD",
            Status = PriceBookStatus.Active,
        };

        await repo.AddAsync(book);
        await context.SaveChangesAsync();

        var loaded = await repo.GetByIdAsync(book.Id);
        loaded.Should().NotBeNull();
        loaded!.Name.Should().Be("Standard 2026");
        loaded.DefaultCurrencyCode.Should().Be("USD");
        loaded.Status.Should().Be(PriceBookStatus.Active);
    }

    [Fact]
    public async Task CodeExistsAsync_TrueAfterInsert_FalseForUnknownCode()
    {
        await using var context = CatalogPricingTestDbContextFactory.Create(TenantId);
        var repo = new PriceBookRepository(context);
        await repo.AddAsync(
            new PriceBook
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                Name = "Weekend Rates",
                Code = "WEEKEND",
                DefaultCurrencyCode = "USD",
            }
        );
        await context.SaveChangesAsync();

        (await repo.CodeExistsAsync("WEEKEND")).Should().BeTrue();
        (await repo.CodeExistsAsync("MISSING")).Should().BeFalse();
    }
}
