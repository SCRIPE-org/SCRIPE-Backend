using CatalogPricing.Domain.Entities;
using Core.Infrastructure.Architecture;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CatalogPricing.Infrastructure.Persistence.Seeding;

public partial class CatalogPricingDevDataSeeder
{
    private sealed record EnterpriseOfferingSpec(
        string Code,
        string CatalogName,
        string Category,
        string OfferingName,
        string Description,
        PricingUnit Unit,
        decimal Price,
        Guid DeptId
    );

    private static readonly EnterpriseOfferingSpec[] EnterpriseOfferingSpecs =
    [
        new(
            "CAT-AHLY-COACH-PASS",
            "Executive Coaching & Performance Package",
            "Coaching",
            "Annual VIP Executive Coaching Retainer",
            "Cross-branch athletic and executive coaching retainer billed per session.",
            PricingUnit.PerSession,
            2400.00m,
            DevSeedConstants.AhlyCoachingDeptId
        ),
        new(
            "CAT-AHLY-CORP-SEMINAR",
            "Enterprise Sports Hospitality & Seminar Access",
            "Hospitality",
            "Corporate Hospitality & Tactical Seminar Pass",
            "Executive seminar and hospitality pass independent of Venue resources.",
            PricingUnit.PerParticipant,
            1850.00m,
            DevSeedConstants.AhlyOpsDeptId
        ),
    ];

    private static async Task SeedEnterpriseOfferingsAsync(
        CatalogPricingDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var tenantId = DevSeedConstants.AhlyTenantId;
        var utcNow = DateTime.UtcNow;

        var tax = await context
            .TaxCategories.IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.TenantId == tenantId && t.Code == "VAT14", ct);
        if (tax is null)
        {
            tax = new TaxCategory
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Code = "VAT14",
                Name = "Egyptian VAT 14%",
                RatePercentage = 0.14m,
                Status = TaxCategoryStatus.Active,
                CreatedAt = utcNow.AddMonths(-6),
            };
            await context.TaxCategories.AddAsync(tax, ct);
        }

        const string bookCode = "PB-AHLY-ENT";
        var book = await context
            .PriceBooks.IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.TenantId == tenantId && p.Code == bookCode, ct);
        if (book is null)
        {
            book = new PriceBook
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Code = bookCode,
                Name = "Al-Ahly Enterprise Catalog Rates 2026",
                Description = "Non-Venue enterprise coaching and corporate rate book.",
                DefaultCurrencyCode = "EGP",
                Status = PriceBookStatus.Active,
                CreatedAt = utcNow.AddMonths(-6),
            };
            await context.PriceBooks.AddAsync(book, ct);
        }

        var version = await context
            .PriceBookVersions.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                v => v.TenantId == tenantId && v.PriceBookId == book.Id && v.VersionNumber == 1,
                ct
            );
        if (version is null)
        {
            version = new PriceBookVersion
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                PriceBookId = book.Id,
                VersionNumber = 1,
                Status = PriceBookVersionStatus.Published,
                EffectiveFromUtc = utcNow.AddMonths(-6),
                PublishedAtUtc = utcNow.AddMonths(-6),
                ConfigurationIdempotencyKey = "seed-pbv-ahly-ent-v1",
                CreatedAt = utcNow.AddMonths(-6),
            };
            await context.PriceBookVersions.AddAsync(version, ct);
        }

        var seeded = 0;
        foreach (var s in EnterpriseOfferingSpecs)
        {
            var item = await context
                .CatalogItems.IgnoreQueryFilters()
                .FirstOrDefaultAsync(i => i.TenantId == tenantId && i.Code == s.Code, ct);
            if (item is null)
            {
                item = new CatalogItem
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    Code = s.Code,
                    Name = s.CatalogName,
                    Description = s.Description,
                    Category = s.Category,
                    Status = CatalogItemStatus.Active,
                    CreatedAt = utcNow.AddMonths(-3),
                };
                await context.CatalogItems.AddAsync(item, ct);
            }

            // Generic non-Venue offering: Branch/Site/Department scoped, zero ResourceRentalOffering rows.
            var offering = await context
                .Offerings.IgnoreQueryFilters()
                .FirstOrDefaultAsync(o => o.TenantId == tenantId && o.CatalogItemId == item.Id, ct);
            if (offering is null)
            {
                offering = new Offering
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    CatalogItemId = item.Id,
                    Name = s.OfferingName,
                    Description = s.Description,
                    Status = OfferingStatus.Published,
                    PublishedAtUtc = utcNow.AddMonths(-2),
                    DefaultCurrencyCode = "EGP",
                    TaxCategoryId = tax.Id,
                    PricingUnit = s.Unit,
                    BranchId = DevSeedConstants.AhlyMainBranchId,
                    SiteId = DevSeedConstants.AhlyMainSiteId,
                    DepartmentId = s.DeptId,
                    CreatedAt = utcNow.AddMonths(-2),
                };
                await context.Offerings.AddAsync(offering, ct);
                seeded++;
            }

            if (
                !await context
                    .PriceEntries.IgnoreQueryFilters()
                    .AnyAsync(
                        e =>
                            e.TenantId == tenantId
                            && e.PriceBookVersionId == version.Id
                            && e.OfferingId == offering.Id,
                        ct
                    )
            )
            {
                await context.PriceEntries.AddAsync(
                    new PriceEntry
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        PriceBookVersionId = version.Id,
                        OfferingId = offering.Id,
                        Priority = 10,
                        UnitPrice = s.Price,
                        CurrencyCode = "EGP",
                        CreatedAt = utcNow.AddMonths(-2),
                    },
                    ct
                );
            }
        }

        await context.SaveChangesAsync(ct);
        if (seeded > 0)
            logger.LogInformation("Seeded {Count} non-Venue CatalogPricing offerings ✅", seeded);
    }
}
