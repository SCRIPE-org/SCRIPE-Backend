using AstraFlow.Assertions;
using CatalogPricing.Application.Tests.TestSupport;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Infrastructure.Services;

namespace CatalogPricing.Application.Tests.Services;

/// <summary>
/// Verifies <see cref="CatalogQuoteLookupReader"/> enforces active status, expiry timestamps,
/// soft deletion, and strict tenant isolation when serving CRM <c>validate.active_quote</c>.
/// </summary>
public sealed class CatalogQuoteLookupReaderTests
{
    [Fact]
    public async Task HasActiveQuoteAsync_ValidatesActiveExpirySoftDeleteAndTenantBoundaries()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        var oppId = Guid.NewGuid();
        var expiredOppId = Guid.NewGuid();
        var deletedOppId = Guid.NewGuid();
        var now = DateTime.UtcNow;

        await using (var db = CatalogPricingTestDbContextFactory.Create(tenantA, dbName))
        {
            db.PriceQuotes.AddRange(
                new PriceQuote
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantA,
                    QuoteNumber = "Q-ACTIVE-01",
                    OfferingId = Guid.NewGuid(),
                    ContactId = contactId,
                    Quantity = 1,
                    RequestedStartUtc = now,
                    RequestedEndUtc = now.AddDays(30),
                    CurrencyCode = "SAR",
                    GrandTotal = 5000m,
                    Status = PriceQuoteStatus.Active,
                    ExpiresAtUtc = now.AddDays(5),
                    SourceEntityTypeKey = "crm.opportunity",
                    SourceEntityId = oppId,
                },
                new PriceQuote
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantA,
                    QuoteNumber = "Q-EXPIRED-02",
                    OfferingId = Guid.NewGuid(),
                    ContactId = Guid.NewGuid(),
                    Quantity = 1,
                    RequestedStartUtc = now.AddDays(-10),
                    RequestedEndUtc = now.AddDays(-5),
                    CurrencyCode = "SAR",
                    GrandTotal = 1000m,
                    Status = PriceQuoteStatus.Active,
                    ExpiresAtUtc = now.AddMinutes(-1),
                    SourceEntityId = expiredOppId,
                },
                new PriceQuote
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantA,
                    QuoteNumber = "Q-DELETED-03",
                    OfferingId = Guid.NewGuid(),
                    ContactId = Guid.NewGuid(),
                    Quantity = 1,
                    RequestedStartUtc = now,
                    RequestedEndUtc = now.AddDays(10),
                    CurrencyCode = "SAR",
                    GrandTotal = 2000m,
                    Status = PriceQuoteStatus.Active,
                    ExpiresAtUtc = now.AddDays(2),
                    SourceEntityId = deletedOppId,
                    IsDeleted = true,
                }
            );
            await db.SaveChangesAsync();
        }

        await using (var readA = CatalogPricingTestDbContextFactory.Create(tenantA, dbName))
        {
            var readerA = new CatalogQuoteLookupReader(readA);

            (await readerA.HasActiveQuoteAsync(tenantA, null, oppId, now)).Should().BeTrue();
            (await readerA.HasActiveQuoteAsync(tenantA, contactId, null, now)).Should().BeTrue();
            (await readerA.HasActiveQuoteAsync(tenantA, null, expiredOppId, now))
                .Should()
                .BeFalse();
            (await readerA.HasActiveQuoteAsync(tenantA, null, deletedOppId, now))
                .Should()
                .BeFalse();
            (await readerA.HasActiveQuoteAsync(tenantB, contactId, oppId, now)).Should().BeFalse();
        }
    }
}
