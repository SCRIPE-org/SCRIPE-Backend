using Core.Application.Abstractions;
using Core.Infrastructure.Database;
using Marketplace.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Marketplace.Infrastructure.Persistence;

/// <summary>
/// Marketplace module database context.
/// NOTE: Audit logs and notifications are centralized in the Identity module.
/// This DbContext does NOT implement IAuditDbContext or INotificationDbContext.
/// </summary>
public abstract class MarketplaceDbContext : BaseDbContext
{
    protected override bool IncludeOutboxInMigrations => true;

    /// <summary>
    /// Initializes the Marketplace DbContext with provider-specific options,
    /// database configuration, and optional current user for audit fields.
    /// </summary>
    public MarketplaceDbContext(
        DbContextOptions options,
        DatabaseOptions databaseOptions,
        ICurrentUser? currentUser = null
    )
        : base(options, databaseOptions, currentUser) { }

    /// <summary>
    /// The logical module name used for schema and connection resolution.
    /// </summary>
    protected override string? ModuleName => "Marketplace";

    /// <summary>
    /// Dedicated schema for the Marketplace module (default: "marketplace").
    /// </summary>
    protected override string? Schema => base.Schema ?? "marketplace";

    // ─── Primary Entities ────────────────────────────────────────
    public DbSet<DeveloperProfile> DeveloperProfiles => Set<DeveloperProfile>();
    public DbSet<AppListing> AppListings => Set<AppListing>();
    public DbSet<AppCategory> AppCategories => Set<AppCategory>();
    public DbSet<AppCategoryMapping> AppCategoryMappings => Set<AppCategoryMapping>();
    public DbSet<AppScreenshot> AppScreenshots => Set<AppScreenshot>();
    public DbSet<AppPricing> AppPricings => Set<AppPricing>();

    // ─── Submission & Review Pipeline ────────────────────────────
    public DbSet<AppSubmission> AppSubmissions => Set<AppSubmission>();
    public DbSet<AppReviewTask> AppReviewTasks => Set<AppReviewTask>();

    // ─── User Reviews ────────────────────────────────────────────
    public DbSet<AppReview> AppReviews => Set<AppReview>();
    public DbSet<AppReviewReply> AppReviewReplies => Set<AppReviewReply>();

    // ─── Financial ───────────────────────────────────────────────
    public DbSet<AppPurchase> AppPurchases => Set<AppPurchase>();
    public DbSet<DeveloperPayout> DeveloperPayouts => Set<DeveloperPayout>();
    public DbSet<MarketplaceCommissionSettings> MarketplaceCommissionSettings =>
        Set<MarketplaceCommissionSettings>();

    // ─── Analytics ───────────────────────────────────────────────
    public DbSet<AppInstallCount> AppInstallCounts => Set<AppInstallCount>();

    /// <summary>
    /// Applies all entity configurations from this assembly via reflection-based scanning.
    /// </summary>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MarketplaceDbContext).Assembly);
        ApplyTenantFilters(modelBuilder);
    }
}
