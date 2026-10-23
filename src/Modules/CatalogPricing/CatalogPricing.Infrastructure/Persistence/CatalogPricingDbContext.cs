using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using CatalogPricing.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CatalogPricing.Infrastructure.Persistence;

/// <summary>
/// CatalogPricing module database context.
/// NOTE: Audit logs and notifications are centralized in the Identity module.
/// This DbContext does NOT implement IAuditDbContext or INotificationDbContext.
/// </summary>
public abstract class CatalogPricingDbContext : BaseDbContext
{
    protected override bool IncludeOutboxInMigrations => true;

    public CatalogPricingDbContext(
        DbContextOptions options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null)
        : base(options, databaseOptions, currentUser)
    {
    }

    /// <summary>
    /// The logical module name used for schema and connection resolution.
    /// </summary>
    protected override string? ModuleName => "CatalogPricing";

    /// <summary>
    /// Dedicated schema for the CatalogPricing module (default: "catalogpricing").
    /// </summary>
    protected override string? Schema => base.Schema ?? "catalogpricing";

    // ── DbSets ──────────────────────────────────────────────
    public DbSet<CatalogItem> CatalogItems => Set<CatalogItem>();
    public DbSet<Offering> Offerings => Set<Offering>();
    public DbSet<ResourceRentalOffering> ResourceRentalOfferings => Set<ResourceRentalOffering>();
    public DbSet<PriceBook> PriceBooks => Set<PriceBook>();
    public DbSet<PriceBookVersion> PriceBookVersions => Set<PriceBookVersion>();
    public DbSet<PriceEntry> PriceEntries => Set<PriceEntry>();
    public DbSet<PricingRule> PricingRules => Set<PricingRule>();
    public DbSet<CustomerAgreementRate> CustomerAgreementRates => Set<CustomerAgreementRate>();
    public DbSet<DiscountRule> DiscountRules => Set<DiscountRule>();
    public DbSet<TaxCategory> TaxCategories => Set<TaxCategory>();
    public DbSet<PriceQuote> PriceQuotes => Set<PriceQuote>();
    public DbSet<PriceQuoteLine> PriceQuoteLines => Set<PriceQuoteLine>();
    public DbSet<PriceQuoteOverride> PriceQuoteOverrides => Set<PriceQuoteOverride>();
    public DbSet<PriceSnapshot> PriceSnapshots => Set<PriceSnapshot>();
    public DbSet<PriceSnapshotLine> PriceSnapshotLines => Set<PriceSnapshotLine>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CatalogPricingDbContext).Assembly);
        ApplyTenantFilters(modelBuilder);
    }
}
