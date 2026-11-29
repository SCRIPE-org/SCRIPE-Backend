using AstraFlow.Assertions;
using CatalogPricing.Application.Tests.TestSupport;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Infrastructure.Persistence.Repositories;

namespace CatalogPricing.Application.Tests.Repositories;

public class PriceQuoteLineRepositoryTests
{
    private static readonly Guid TenantId = Guid.NewGuid();

    [Fact]
    public async Task AddAsync_ThenGetByIdAsync_RoundTripsSignedAmount()
    {
        await using var context = CatalogPricingTestDbContextFactory.Create(TenantId);
        var repo = new PriceQuoteLineRepository(context);
        var quoteId = Guid.NewGuid();
        var line = new PriceQuoteLine
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            PriceQuoteId = quoteId,
            Description = "Weekend discount",
            LineType = PriceQuoteLineType.Discount,
            Amount = -10m,
            SortOrder = 2,
        };

        await repo.AddAsync(line);
        await context.SaveChangesAsync();

        var loaded = await repo.GetByIdAsync(line.Id);
        loaded.Should().NotBeNull();
        loaded!.Amount.Should().Be(-10m);
        loaded.LineType.Should().Be(PriceQuoteLineType.Discount);
    }

    [Fact]
    public async Task GetByQuoteIdAsync_ValidationPath_ReturnsLinesInSortOrder()
    {
        await using var context = CatalogPricingTestDbContextFactory.Create(TenantId);
        var repo = new PriceQuoteLineRepository(context);
        var quoteId = Guid.NewGuid();

        await repo.AddAsync(
            new PriceQuoteLine
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                PriceQuoteId = quoteId,
                Description = "Tax",
                LineType = PriceQuoteLineType.Tax,
                Amount = 9m,
                SortOrder = 3,
            }
        );
        await repo.AddAsync(
            new PriceQuoteLine
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                PriceQuoteId = quoteId,
                Description = "Base rate",
                LineType = PriceQuoteLineType.BaseCharge,
                Amount = 100m,
                SortOrder = 1,
            }
        );
        await repo.AddAsync(
            new PriceQuoteLine
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                PriceQuoteId = quoteId,
                Description = "Discount",
                LineType = PriceQuoteLineType.Discount,
                Amount = -10m,
                SortOrder = 2,
            }
        );
        await repo.AddAsync(
            new PriceQuoteLine
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                PriceQuoteId = Guid.NewGuid(),
                Description = "Other quote",
                LineType = PriceQuoteLineType.BaseCharge,
                Amount = 5m,
                SortOrder = 1,
            }
        );
        await context.SaveChangesAsync();

        var results = await repo.GetByQuoteIdAsync(quoteId);

        results.Should().HaveCount(3);
        results.Select(l => l.SortOrder).Should().ContainInOrder(1, 2, 3);
        results.Select(l => l.Description).Should().ContainInOrder("Base rate", "Discount", "Tax");
    }
}
