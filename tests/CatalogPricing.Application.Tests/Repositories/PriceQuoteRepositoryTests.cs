using AstraFlow.Assertions;
using CatalogPricing.Application.Tests.TestSupport;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Infrastructure.Persistence.Repositories;

namespace CatalogPricing.Application.Tests.Repositories;

public class PriceQuoteRepositoryTests
{
    private static readonly Guid TenantId = Guid.NewGuid();

    private static PriceQuote NewQuote(
        string quoteNumber,
        PriceQuoteStatus status,
        DateTime expiresAtUtc
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            TenantId = TenantId,
            QuoteNumber = quoteNumber,
            OfferingId = Guid.NewGuid(),
            ContactId = Guid.NewGuid(),
            Quantity = 1,
            RequestedStartUtc = new DateTime(2026, 8, 10, 9, 0, 0, DateTimeKind.Utc),
            RequestedEndUtc = new DateTime(2026, 8, 10, 10, 0, 0, DateTimeKind.Utc),
            CurrencyCode = "USD",
            SubtotalAmount = 100m,
            DiscountAmount = 10m,
            TaxAmount = 9m,
            RoundingAdjustment = 0m,
            GrandTotal = 99m,
            Status = status,
            ExpiresAtUtc = expiresAtUtc,
        };

    [Fact]
    public async Task AddAsync_ThenGetByIdAsync_RoundTripsCommercialTotals()
    {
        await using var context = CatalogPricingTestDbContextFactory.Create(TenantId);
        var repo = new PriceQuoteRepository(context);
        var quote = NewQuote("Q-000001", PriceQuoteStatus.Active, DateTime.UtcNow.AddMinutes(15));

        await repo.AddAsync(quote);
        await context.SaveChangesAsync();

        var loaded = await repo.GetByIdAsync(quote.Id);
        loaded.Should().NotBeNull();
        loaded!.SubtotalAmount.Should().Be(100m);
        loaded.DiscountAmount.Should().Be(10m);
        loaded.TaxAmount.Should().Be(9m);
        loaded.GrandTotal.Should().Be(99m);
        // GrandTotal must equal Subtotal - Discount + Tax + Rounding (Architecture Map §4.3).
        (
            loaded.SubtotalAmount
            - loaded.DiscountAmount
            + loaded.TaxAmount
            + loaded.RoundingAdjustment
        )
            .Should()
            .Be(loaded.GrandTotal);
    }

    [Fact]
    public async Task QuoteNumberExistsAsync_ValidationPath_TrueAfterInsert()
    {
        await using var context = CatalogPricingTestDbContextFactory.Create(TenantId);
        var repo = new PriceQuoteRepository(context);
        await repo.AddAsync(
            NewQuote("Q-000002", PriceQuoteStatus.Active, DateTime.UtcNow.AddMinutes(15))
        );
        await context.SaveChangesAsync();

        (await repo.QuoteNumberExistsAsync("Q-000002")).Should().BeTrue();
        (await repo.QuoteNumberExistsAsync("Q-999999")).Should().BeFalse();
    }

    [Fact]
    public async Task ExpiryDiscoveryAndTenantCandidates_OnlyReturnActivePastExpiryRows()
    {
        await using var context = CatalogPricingTestDbContextFactory.Create(TenantId);
        var repo = new PriceQuoteRepository(context);
        var now = new DateTime(2026, 8, 8, 12, 0, 0, DateTimeKind.Utc);

        var expiredActive = NewQuote(
            "Q-EXPIRED-ACTIVE",
            PriceQuoteStatus.Active,
            now.AddMinutes(-1)
        );
        var expiredAlready = NewQuote(
            "Q-ALREADY-EXPIRED",
            PriceQuoteStatus.Expired,
            now.AddMinutes(-5)
        );
        var stillActive = NewQuote("Q-STILL-ACTIVE", PriceQuoteStatus.Active, now.AddMinutes(30));

        await repo.AddAsync(expiredActive);
        await repo.AddAsync(expiredAlready);
        await repo.AddAsync(stillActive);
        await context.SaveChangesAsync();

        var tenantIds = await repo.GetDistinctTenantIdsWithExpiredActiveQuotesAsync(now);
        var results = await repo.GetExpiredActiveQuotesForTenantAsync(TenantId, now);

        tenantIds.Should().ContainSingle().Which.Should().Be(TenantId);
        results.Should().ContainSingle(q => q.QuoteNumber == "Q-EXPIRED-ACTIVE");
    }
}
