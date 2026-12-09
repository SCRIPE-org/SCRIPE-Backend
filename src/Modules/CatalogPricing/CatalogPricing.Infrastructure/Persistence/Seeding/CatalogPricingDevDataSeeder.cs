using CatalogPricing.Domain.Entities;
using Core.Infrastructure.Architecture;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CatalogPricing.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development data seeder for CatalogPricing module.
/// Seeds tax categories, catalog items, price books, published versions, price entries,
/// offerings, and resource rental configurations linked to Venue schedulable resources.
/// </summary>
public partial class CatalogPricingDevDataSeeder : IModuleDevDataSeeder
{
    public string ModuleName => "CatalogPricing";
    public int Order => 80;

    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("CatalogPricingDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<CatalogPricingDbContext>();

        var tenantCatalogConfigs = new[]
        {
            new
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                TaxCode = "VAT14",
                TaxName = "Egyptian VAT 14%",
                TaxRate = 0.14m,
                IsTaxInclusive = false,
                CatalogItemId = DevSeedConstants.AhlyPitchCatalogItemId,
                CatalogCode = "CAT-AHLY-PITCH",
                CatalogName = "11v11 Natural Turf Stadium Pitch",
                OfferingName = "11v11 Pitch Prime Hours (60 min)",
                Currency = "EGP",
                UnitPrice = 1200.00m,
                PriceBookId = DevSeedConstants.AhlyStandardPriceBookId,
                PriceBookCode = "PB-AHLY-STD",
                PriceBookName = "Al-Ahly Standard Pitch Rates 2026",
                ResourceId = DevSeedConstants.AhlyCourt1Id, // linked court resource
            },
            new
            {
                TenantId = DevSeedConstants.CityTenantId,
                TaxCode = "VAT20",
                TaxName = "UK Standard VAT 20%",
                TaxRate = 0.20m,
                IsTaxInclusive = false,
                CatalogItemId = DevSeedConstants.CityPitchCatalogItemId,
                CatalogCode = "CAT-CITY-PITCH",
                CatalogName = "Elite Performance Pitch Rental",
                OfferingName = "Performance Pitch Hourly Hire",
                Currency = "GBP",
                UnitPrice = 150.00m,
                PriceBookId = DevSeedConstants.CityStandardPriceBookId,
                PriceBookCode = "PB-CITY-STD",
                PriceBookName = "City FC Performance Ground Rates 2026",
                ResourceId = DevSeedConstants.CityPitchFacilityId,
            },
            new
            {
                TenantId = DevSeedConstants.FalconTenantId,
                TaxCode = "VAT5",
                TaxName = "UAE Federal VAT 5%",
                TaxRate = 0.05m,
                IsTaxInclusive = true,
                CatalogItemId = DevSeedConstants.FalconPadelCatalogItemId,
                CatalogCode = "CAT-FALCON-PADEL",
                CatalogName = "Panoramic Padel Court Booking",
                OfferingName = "Padel Panoramic Peak Slot (90 min)",
                Currency = "AED",
                UnitPrice = 320.00m,
                PriceBookId = DevSeedConstants.FalconStandardPriceBookId,
                PriceBookCode = "PB-FALCON-STD",
                PriceBookName = "Desert Falcons Racquet Rates 2026",
                ResourceId = DevSeedConstants.FalconRacquetFacilityId,
            },
            new
            {
                TenantId = DevSeedConstants.ApexTenantId,
                TaxCode = "SALES_TAX",
                TaxName = "Texas State Sales Tax 8.25%",
                TaxRate = 0.0825m,
                IsTaxInclusive = false,
                CatalogItemId = DevSeedConstants.ApexPoolCatalogItemId,
                CatalogCode = "CAT-APEX-POOL",
                CatalogName = "Olympic 50m Pool Lane Hire",
                OfferingName = "Olympic Lane 60m Training Slot",
                Currency = "USD",
                UnitPrice = 85.00m,
                PriceBookId = DevSeedConstants.ApexStandardPriceBookId,
                PriceBookCode = "PB-APEX-STD",
                PriceBookName = "Apex Aquatics Standard Rates 2026",
                ResourceId = DevSeedConstants.ApexAquaticsFacilityId,
            },
            new
            {
                TenantId = DevSeedConstants.CommunityTenantId,
                TaxCode = "VAT14",
                TaxName = "Egyptian VAT 14%",
                TaxRate = 0.14m,
                IsTaxInclusive = false,
                CatalogItemId = Guid.Parse("55555555-ca01-ca01-ca01-555555555555"),
                CatalogCode = "CAT-COMM-TURF",
                CatalogName = "Grassroots Multi-Purpose Turf",
                OfferingName = "Community Field 60m Pass",
                Currency = "EGP",
                UnitPrice = 150.00m,
                PriceBookId = Guid.Parse("55555555-cb01-cb01-cb01-555555555555"),
                PriceBookCode = "PB-COMM-STD",
                PriceBookName = "Community Subsidized Rates 2026",
                ResourceId = DevSeedConstants.CommunityHubFacilityId,
            },
            new
            {
                TenantId = DevSeedConstants.ArabContractorsTenantId,
                TaxCode = "VAT14",
                TaxName = "Egyptian VAT 14%",
                TaxRate = 0.14m,
                IsTaxInclusive = false,
                CatalogItemId = DevSeedConstants.ArabContractorsPitchCatalogItemId,
                CatalogCode = "CAT-ACFC-PITCH",
                CatalogName = "Othman Stadium 11v11 FIFA Pro Turf",
                OfferingName = "ACFC Stadium Pitch Prime Slot (60 min)",
                Currency = "EGP",
                UnitPrice = 950.00m,
                PriceBookId = DevSeedConstants.ArabContractorsStandardPriceBookId,
                PriceBookCode = "PB-ACFC-STD",
                PriceBookName = "Arab Contractors FC Official Rates 2026",
                ResourceId = DevSeedConstants.ArabContractorsPitch11v11Id,
            },
        };

        foreach (var c in tenantCatalogConfigs)
        {
            // 1. Tax Category
            var tax = await context
                .TaxCategories.IgnoreQueryFilters()
                .FirstOrDefaultAsync(t => t.TenantId == c.TenantId && t.Code == c.TaxCode, ct);
            if (tax == null)
            {
                tax = new TaxCategory
                {
                    Id = Guid.NewGuid(),
                    TenantId = c.TenantId,
                    Code = c.TaxCode,
                    Name = c.TaxName,
                    RatePercentage = c.TaxRate,
                    IsInclusive = c.IsTaxInclusive,
                    Status = TaxCategoryStatus.Active,
                    CreatedAt = DateTime.UtcNow.AddMonths(-9),
                };
                await context.TaxCategories.AddAsync(tax, ct);
                await context.SaveChangesAsync(ct);
            }

            // 2. Catalog Item
            var catalogItem = await context
                .CatalogItems.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    ci => ci.TenantId == c.TenantId && ci.Code == c.CatalogCode,
                    ct
                );
            if (catalogItem == null)
            {
                catalogItem = new CatalogItem
                {
                    Id = c.CatalogItemId,
                    TenantId = c.TenantId,
                    Code = c.CatalogCode,
                    Name = c.CatalogName,
                    Description = $"Catalog item for {c.CatalogName}",
                    Category = "Facility Rental",
                    Status = CatalogItemStatus.Active,
                    CreatedAt = DateTime.UtcNow.AddMonths(-9),
                };
                await context.CatalogItems.AddAsync(catalogItem, ct);
                await context.SaveChangesAsync(ct);
            }

            // 3. Offering
            var offering = await context
                .Offerings.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    o => o.TenantId == c.TenantId && o.CatalogItemId == catalogItem.Id,
                    ct
                );
            if (offering == null)
            {
                offering = new Offering
                {
                    Id = Guid.NewGuid(),
                    TenantId = c.TenantId,
                    CatalogItemId = catalogItem.Id,
                    Name = c.OfferingName,
                    Description = $"Purchasable offering for {c.OfferingName}",
                    Status = OfferingStatus.Published,
                    PublishedAtUtc = DateTime.UtcNow.AddMonths(-8),
                    DefaultCurrencyCode = c.Currency,
                    TaxCategoryId = tax.Id,
                    PricingUnit = PricingUnit.PerHour,
                    CreatedAt = DateTime.UtcNow.AddMonths(-8),
                };
                await context.Offerings.AddAsync(offering, ct);
                await context.SaveChangesAsync(ct);
            }

            // 4. Price Book
            var priceBook = await context
                .PriceBooks.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    pb => pb.TenantId == c.TenantId && pb.Code == c.PriceBookCode,
                    ct
                );
            if (priceBook == null)
            {
                priceBook = new PriceBook
                {
                    Id = c.PriceBookId,
                    TenantId = c.TenantId,
                    Code = c.PriceBookCode,
                    Name = c.PriceBookName,
                    Description = $"Commercial price book for {c.PriceBookName}",
                    DefaultCurrencyCode = c.Currency,
                    Status = PriceBookStatus.Active,
                    CreatedAt = DateTime.UtcNow.AddMonths(-9),
                };
                await context.PriceBooks.AddAsync(priceBook, ct);
                await context.SaveChangesAsync(ct);
            }

            // 5. Price Book Version
            var version = await context
                .PriceBookVersions.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    v => v.PriceBookId == priceBook.Id && v.VersionNumber == 1,
                    ct
                );
            if (version == null)
            {
                version = new PriceBookVersion
                {
                    Id = Guid.NewGuid(),
                    TenantId = c.TenantId,
                    PriceBookId = priceBook.Id,
                    VersionNumber = 1,
                    Status = PriceBookVersionStatus.Published,
                    EffectiveFromUtc = DateTime.UtcNow.AddMonths(-12),
                    EffectiveToUtc = null,
                    PublishedAtUtc = DateTime.UtcNow.AddMonths(-9),
                    CreatedAt = DateTime.UtcNow.AddMonths(-9),
                };
                await context.PriceBookVersions.AddAsync(version, ct);
                await context.SaveChangesAsync(ct);
            }

            // 6. Price Entry
            var priceEntry = await context
                .PriceEntries.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    pe => pe.PriceBookVersionId == version.Id && pe.OfferingId == offering.Id,
                    ct
                );
            if (priceEntry == null)
            {
                priceEntry = new PriceEntry
                {
                    Id = Guid.NewGuid(),
                    TenantId = c.TenantId,
                    PriceBookVersionId = version.Id,
                    OfferingId = offering.Id,
                    Priority = 10,
                    UnitPrice = c.UnitPrice,
                    CurrencyCode = c.Currency,
                    CreatedAt = DateTime.UtcNow.AddMonths(-9),
                };
                await context.PriceEntries.AddAsync(priceEntry, ct);
                await context.SaveChangesAsync(ct);
            }

            // 7. Resource Rental Offering
            var rentalOffering = await context
                .ResourceRentalOfferings.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    r => r.TenantId == c.TenantId && r.OfferingId == offering.Id,
                    ct
                );
            if (rentalOffering == null)
            {
                rentalOffering = new ResourceRentalOffering
                {
                    Id = Guid.NewGuid(),
                    TenantId = c.TenantId,
                    OfferingId = offering.Id,
                    PriceBookId = priceBook.Id,
                    ResourceId = c.ResourceId,
                    MinDurationMinutes = 60,
                    MaxDurationMinutes = 240,
                    IncrementMinutes = 30,
                    Version = 1,
                    CreatedAt = DateTime.UtcNow.AddMonths(-8),
                };
                await context.ResourceRentalOfferings.AddAsync(rentalOffering, ct);
                await context.SaveChangesAsync(ct);
            }

            // 8. Conditional rules (DiscountRule) are deliberately omitted from rental offerings
            // because CalculatePriceQuoteCommandHandler rejects offerings with conditional rules
            // until a typed-rule evaluation slice is introduced.
        }

        // Seed rental offerings for all other Ahly court resources
        var ahlyTax = await context
            .TaxCategories.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                t => t.TenantId == DevSeedConstants.AhlyTenantId && t.Code == "VAT14",
                ct
            );
        var ahlyCatalogItem = await context
            .CatalogItems.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                ci => ci.TenantId == DevSeedConstants.AhlyTenantId && ci.Code == "CAT-AHLY-PITCH",
                ct
            );
        var ahlyPriceBook = await context
            .PriceBooks.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                pb => pb.TenantId == DevSeedConstants.AhlyTenantId && pb.Code == "PB-AHLY-STD",
                ct
            );
        var ahlyVersion =
            ahlyPriceBook == null
                ? null
                : await context
                    .PriceBookVersions.IgnoreQueryFilters()
                    .FirstOrDefaultAsync(
                        v => v.PriceBookId == ahlyPriceBook.Id && v.VersionNumber == 1,
                        ct
                    );

        if (
            ahlyTax != null
            && ahlyCatalogItem != null
            && ahlyPriceBook != null
            && ahlyVersion != null
        )
        {
            foreach (var courtId in DevSeedConstants.AllAhlyCourtIds)
            {
                var existingRental = await context
                    .ResourceRentalOfferings.IgnoreQueryFilters()
                    .FirstOrDefaultAsync(
                        r => r.TenantId == DevSeedConstants.AhlyTenantId && r.ResourceId == courtId,
                        ct
                    );

                if (existingRental == null)
                {
                    var courtOffering = new Offering
                    {
                        Id = Guid.NewGuid(),
                        TenantId = DevSeedConstants.AhlyTenantId,
                        CatalogItemId = ahlyCatalogItem.Id,
                        Name = $"Court Rental ({courtId:N})",
                        Description = "Purchasable rental offering for court",
                        Status = OfferingStatus.Published,
                        PublishedAtUtc = DateTime.UtcNow.AddMonths(-8),
                        DefaultCurrencyCode = "EGP",
                        TaxCategoryId = ahlyTax.Id,
                        PricingUnit = PricingUnit.PerHour,
                        CreatedAt = DateTime.UtcNow.AddMonths(-8),
                    };
                    await context.Offerings.AddAsync(courtOffering, ct);
                    await context.SaveChangesAsync(ct);

                    var courtPriceEntry = new PriceEntry
                    {
                        Id = Guid.NewGuid(),
                        TenantId = DevSeedConstants.AhlyTenantId,
                        PriceBookVersionId = ahlyVersion.Id,
                        OfferingId = courtOffering.Id,
                        Priority = 10,
                        UnitPrice = 1200.00m,
                        CurrencyCode = "EGP",
                        CreatedAt = DateTime.UtcNow.AddMonths(-9),
                    };
                    await context.PriceEntries.AddAsync(courtPriceEntry, ct);

                    var courtRental = new ResourceRentalOffering
                    {
                        Id = Guid.NewGuid(),
                        TenantId = DevSeedConstants.AhlyTenantId,
                        OfferingId = courtOffering.Id,
                        PriceBookId = ahlyPriceBook.Id,
                        ResourceId = courtId,
                        MinDurationMinutes = 60,
                        MaxDurationMinutes = 240,
                        IncrementMinutes = 30,
                        Version = 1,
                        CreatedAt = DateTime.UtcNow.AddMonths(-8),
                    };
                    await context.ResourceRentalOfferings.AddAsync(courtRental, ct);
                    await context.SaveChangesAsync(ct);
                }
            }
        }

        // Seed rental offerings for all other Arab Contractors FC resources
        var acfcTax = await context
            .TaxCategories.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                t => t.TenantId == DevSeedConstants.ArabContractorsTenantId && t.Code == "VAT14",
                ct
            );
        var acfcCatalogItem = await context
            .CatalogItems.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                ci =>
                    ci.TenantId == DevSeedConstants.ArabContractorsTenantId
                    && ci.Code == "CAT-ACFC-PITCH",
                ct
            );
        var acfcPriceBook = await context
            .PriceBooks.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                pb =>
                    pb.TenantId == DevSeedConstants.ArabContractorsTenantId
                    && pb.Code == "PB-ACFC-STD",
                ct
            );
        var acfcVersion =
            acfcPriceBook == null
                ? null
                : await context
                    .PriceBookVersions.IgnoreQueryFilters()
                    .FirstOrDefaultAsync(
                        v => v.PriceBookId == acfcPriceBook.Id && v.VersionNumber == 1,
                        ct
                    );

        if (
            acfcTax != null
            && acfcCatalogItem != null
            && acfcPriceBook != null
            && acfcVersion != null
        )
        {
            foreach (var courtId in DevSeedConstants.AllArabContractorsCourtIds)
            {
                var existingRental = await context
                    .ResourceRentalOfferings.IgnoreQueryFilters()
                    .FirstOrDefaultAsync(
                        r =>
                            r.TenantId == DevSeedConstants.ArabContractorsTenantId
                            && r.ResourceId == courtId,
                        ct
                    );

                if (existingRental == null)
                {
                    var courtOffering = new Offering
                    {
                        Id = Guid.NewGuid(),
                        TenantId = DevSeedConstants.ArabContractorsTenantId,
                        CatalogItemId = acfcCatalogItem.Id,
                        Name = $"ACFC Facility Rental ({courtId:N})",
                        Description =
                            "Purchasable rental offering for Arab Contractors FC resource",
                        Status = OfferingStatus.Published,
                        PublishedAtUtc = DateTime.UtcNow.AddMonths(-8),
                        DefaultCurrencyCode = "EGP",
                        TaxCategoryId = acfcTax.Id,
                        PricingUnit = PricingUnit.PerHour,
                        CreatedAt = DateTime.UtcNow.AddMonths(-8),
                    };
                    await context.Offerings.AddAsync(courtOffering, ct);
                    await context.SaveChangesAsync(ct);

                    var courtPriceEntry = new PriceEntry
                    {
                        Id = Guid.NewGuid(),
                        TenantId = DevSeedConstants.ArabContractorsTenantId,
                        PriceBookVersionId = acfcVersion.Id,
                        OfferingId = courtOffering.Id,
                        Priority = 10,
                        UnitPrice = 950.00m,
                        CurrencyCode = "EGP",
                        CreatedAt = DateTime.UtcNow.AddMonths(-9),
                    };
                    await context.PriceEntries.AddAsync(courtPriceEntry, ct);

                    var courtRental = new ResourceRentalOffering
                    {
                        Id = Guid.NewGuid(),
                        TenantId = DevSeedConstants.ArabContractorsTenantId,
                        OfferingId = courtOffering.Id,
                        PriceBookId = acfcPriceBook.Id,
                        ResourceId = courtId,
                        MinDurationMinutes = 60,
                        MaxDurationMinutes = 240,
                        IncrementMinutes = 30,
                        Version = 1,
                        CreatedAt = DateTime.UtcNow.AddMonths(-8),
                    };
                    await context.ResourceRentalOfferings.AddAsync(courtRental, ct);
                    await context.SaveChangesAsync(ct);
                }
            }
        }

        await SeedEnterpriseOfferingsAsync(context, logger, ct);

        logger.LogInformation("CatalogPricing dev data seeding complete ✅");
    }
}
