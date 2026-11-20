using AstraFlow.Assertions;
using CatalogPricing.Application.Tests.TestSupport;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Infrastructure.Persistence.Repositories;

namespace CatalogPricing.Application.Tests.Repositories;

public class DiscountRuleRepositoryTests
{
    private static readonly Guid TenantId = Guid.NewGuid();

    [Fact]
    public async Task AddAsync_ThenGetByIdAsync_PercentageOff_CurrencyCodeStaysNull()
    {
        await using var context = CatalogPricingTestDbContextFactory.Create(TenantId);
        var repo = new DiscountRuleRepository(context);
        var offeringId = Guid.NewGuid();
        var discount = new DiscountRule
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            OfferingId = offeringId,
            Priority = 10,
            StackingPolicy = StackingPolicy.Cumulative,
            CalculationType = DiscountCalculationType.PercentageOff,
            Value = 0.10m,
            CurrencyCode = null,
            EffectiveFromUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        };

        await repo.AddAsync(discount);
        await context.SaveChangesAsync();

        var loaded = await repo.GetByIdAsync(discount.Id);
        loaded.Should().NotBeNull();
        loaded!.Value.Should().Be(0.10m);
        loaded.CurrencyCode.Should().BeNull();
        loaded.StackingPolicy.Should().Be(StackingPolicy.Cumulative);
    }

    [Fact]
    public async Task AddAsync_ThenGetByIdAsync_AmountOff_CarriesCurrencyCode()
    {
        await using var context = CatalogPricingTestDbContextFactory.Create(TenantId);
        var repo = new DiscountRuleRepository(context);
        var discount = new DiscountRule
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            OfferingId = Guid.NewGuid(),
            Priority = 5,
            CalculationType = DiscountCalculationType.AmountOff,
            Value = 15m,
            CurrencyCode = "USD",
            EffectiveFromUtc = DateTime.UtcNow,
        };

        await repo.AddAsync(discount);
        await context.SaveChangesAsync();

        var loaded = await repo.GetByIdAsync(discount.Id);
        loaded!.CalculationType.Should().Be(DiscountCalculationType.AmountOff);
        loaded.CurrencyCode.Should().Be("USD");
    }

    [Fact]
    public async Task GetByOfferingIdAsync_ValidationPath_OrdersByPriorityDescending()
    {
        await using var context = CatalogPricingTestDbContextFactory.Create(TenantId);
        var repo = new DiscountRuleRepository(context);
        var offeringId = Guid.NewGuid();

        await repo.AddAsync(
            new DiscountRule
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                OfferingId = offeringId,
                Priority = 1,
                Value = 0.05m,
                EffectiveFromUtc = DateTime.UtcNow,
            }
        );
        await repo.AddAsync(
            new DiscountRule
            {
                Id = Guid.NewGuid(),
                TenantId = TenantId,
                OfferingId = offeringId,
                Priority = 20,
                Value = 0.20m,
                EffectiveFromUtc = DateTime.UtcNow,
            }
        );
        await context.SaveChangesAsync();

        var results = await repo.GetByOfferingIdAsync(offeringId);

        results.Select(r => r.Priority).Should().ContainInOrder(20, 1);
    }
}
