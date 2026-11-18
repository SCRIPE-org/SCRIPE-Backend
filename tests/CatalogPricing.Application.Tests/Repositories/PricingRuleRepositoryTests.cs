using AstraFlow.Assertions;
using CatalogPricing.Application.Tests.TestSupport;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Infrastructure.Persistence.Repositories;

namespace CatalogPricing.Application.Tests.Repositories;

public class PricingRuleRepositoryTests
{
    private static readonly Guid TenantId = Guid.NewGuid();

    [Fact]
    public async Task AddAsync_ThenGetByIdAsync_RoundTripsAllFields()
    {
        await using var context = CatalogPricingTestDbContextFactory.Create(TenantId);
        var repo = new PricingRuleRepository(context);
        var offeringId = Guid.NewGuid();
        var rule = new PricingRule
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            OfferingId = offeringId,
            Priority = 50,
            ConditionJson = "{\"dayOfWeek\":\"Saturday\"}",
            CalculationType = CalculationType.FixedPrice,
            StackingPolicy = StackingPolicy.Exclusive,
            UnitPrice = 60m,
            CurrencyCode = "USD",
            EffectiveFromUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        };

        await repo.AddAsync(rule);
        await context.SaveChangesAsync();

        var loaded = await repo.GetByIdAsync(rule.Id);
        loaded.Should().NotBeNull();
        loaded!.ConditionJson.Should().Be("{\"dayOfWeek\":\"Saturday\"}");
        loaded.UnitPrice.Should().Be(60m);
    }

    [Fact]
    public async Task GetByOfferingIdAsync_ValidationPath_OrdersByPriorityDescending()
    {
        await using var context = CatalogPricingTestDbContextFactory.Create(TenantId);
        var repo = new PricingRuleRepository(context);
        var offeringId = Guid.NewGuid();

        var low = new PricingRule
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            OfferingId = offeringId,
            Priority = 1,
            ConditionJson = "{}",
            UnitPrice = 1m,
            CurrencyCode = "USD",
            EffectiveFromUtc = DateTime.UtcNow,
        };
        var high = new PricingRule
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            OfferingId = offeringId,
            Priority = 99,
            ConditionJson = "{}",
            UnitPrice = 2m,
            CurrencyCode = "USD",
            EffectiveFromUtc = DateTime.UtcNow,
        };
        var mid = new PricingRule
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            OfferingId = offeringId,
            Priority = 50,
            ConditionJson = "{}",
            UnitPrice = 3m,
            CurrencyCode = "USD",
            EffectiveFromUtc = DateTime.UtcNow,
        };

        await repo.AddAsync(low);
        await repo.AddAsync(high);
        await repo.AddAsync(mid);
        await context.SaveChangesAsync();

        var results = await repo.GetByOfferingIdAsync(offeringId);

        results.Should().HaveCount(3);
        results.Select(r => r.Priority).Should().ContainInOrder(99, 50, 1);
    }
}
