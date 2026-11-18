using Core.Infrastructure.Architecture;
using Marketplace.Domain.Entities;
using Marketplace.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Marketplace.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development data seeder for Marketplace module.
/// Seeds developer profiles, sports tactical app listings, and review telemetry.
/// </summary>
public class MarketplaceDevDataSeeder : IModuleDevDataSeeder
{
    public string ModuleName => "Marketplace";
    public int Order => 130;

    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("MarketplaceDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<MarketplaceDbContext>();

        // 1. Developer Profile (Scripe Labs)
        var devProfile = await context
            .DeveloperProfiles.IgnoreQueryFilters()
            .FirstOrDefaultAsync(d => d.Id == DevSeedConstants.ScripeLabsDevProfileId, ct);
        if (devProfile == null)
        {
            devProfile = new DeveloperProfile
            {
                Id = DevSeedConstants.ScripeLabsDevProfileId,
                TenantId = DevSeedConstants.AhlyTenantId,
                DeveloperName = "Scripe Innovation & Sports AI Labs",
                Website = "https://scripe.io/labs",
                SupportEmail = "labs@scripe.io",
                Bio =
                    "Official sports analytics, match intelligence, and computer vision add-ons for the SCRIPE OS.",
                IsVerified = true,
                StripeConnectAccountId = "acct_dev_scripe_labs_9988",
                CommissionRateOverride = 0.15m,
                CreatedAt = DateTime.UtcNow.AddMonths(-10),
            };
            await context.DeveloperProfiles.AddAsync(devProfile, ct);
            await context.SaveChangesAsync(ct);
        }

        // 2. App Listings
        var appConfigs = new[]
        {
            new
            {
                Id = DevSeedConstants.PitchHeatmapAppId,
                PluginId = Guid.Parse("11111111-9999-9999-9999-111111111111"),
                Name = "Pitch Heatmap & Tactical Tracker",
                Tagline = "Real-time positional player heatmaps and sprint velocity telemetry from pitch cameras",
                Description = "Processes tactical video streams from venue cameras to compute team formation density, high-speed running meters, and pressing efficiency.",
                IconUrl = "https://cdn.scripe.io/marketplace/icons/pitch-heatmap.svg",
                Version = "2.1.0",
                IsPublished = true,
                IsFeatured = true,
                Rating = 4.9m,
                Reviews = 18,
                TotalInstalls = 120,
                ActiveInstalls = 95,
            },
            new
            {
                Id = DevSeedConstants.TacticsBoardAppId,
                PluginId = Guid.Parse("11111111-9999-9999-9999-222222222222"),
                Name = "Digital Set-Piece Studio & Playbook",
                Tagline = "Interactive set-piece board with 3D animation export for tablet matchday briefing",
                Description = "Enables tactical coaches to choreograph corner kicks, free kicks, and pressing traps with animated trajectory simulation.",
                IconUrl = "https://cdn.scripe.io/marketplace/icons/tactics-board.svg",
                Version = "1.5.4",
                IsPublished = true,
                IsFeatured = false,
                Rating = 4.7m,
                Reviews = 24,
                TotalInstalls = 250,
                ActiveInstalls = 210,
            },
        };

        foreach (var ac in appConfigs)
        {
            var listing = await context
                .AppListings.IgnoreQueryFilters()
                .FirstOrDefaultAsync(l => l.Id == ac.Id, ct);
            if (listing == null)
            {
                listing = new AppListing
                {
                    Id = ac.Id,
                    DeveloperProfileId = devProfile.Id,
                    PluginId = ac.PluginId,
                    Name = ac.Name,
                    Tagline = ac.Tagline,
                    Description = ac.Description,
                    IconUrl = ac.IconUrl,
                    Version = ac.Version,
                    IsPublished = ac.IsPublished,
                    IsFeatured = ac.IsFeatured,
                    AverageRating = ac.Rating,
                    ReviewCount = ac.Reviews,
                    TotalInstalls = ac.TotalInstalls,
                    ActiveInstalls = ac.ActiveInstalls,
                    CreatedAt = DateTime.UtcNow.AddMonths(-6),
                };
                await context.AppListings.AddAsync(listing, ct);
                await context.SaveChangesAsync(ct);

                // Add sample review from Ahly
                var review = new AppReview
                {
                    Id = Guid.NewGuid(),
                    AppListingId = listing.Id,
                    TenantId = DevSeedConstants.AhlyTenantId,
                    UserId = DevSeedConstants.AhlySuperAdminId,
                    Rating = 5,
                    Title = "Essential for our U19 match analysis",
                    Content =
                        "We run this on pitch 1 recordings. The heatmaps and pressing reports save our technical staff hours.",
                    CreatedAt = DateTime.UtcNow.AddMonths(-2),
                };
                await context.AppReviews.AddAsync(review, ct);
                await context.SaveChangesAsync(ct);

                var acfcReview = new AppReview
                {
                    Id = Guid.NewGuid(),
                    AppListingId = listing.Id,
                    TenantId = DevSeedConstants.ArabContractorsTenantId,
                    UserId = DevSeedConstants.ArabContractorsSuperAdminId,
                    Rating = 5,
                    Title = "Essential for Othman Stadium match preparation",
                    Content =
                        "Coach Ahmed Hassan and our technical staff rely on this daily for U-21 and first-team tactical prep.",
                    CreatedAt = DateTime.UtcNow.AddMonths(-1),
                };
                await context.AppReviews.AddAsync(acfcReview, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        // 3. App Categories
        var categories = new[]
        {
            new AppCategory
            {
                Id = Guid.NewGuid(),
                NameEn = "Match Analytics & Tactics",
                NameAr = "تحليلات المباريات والتكتيك",
                Slug = "analytics-tactics",
                Icon = "chart-scatter",
                Description = "Computer vision, heatmaps, and positional telemetry add-ons",
                SortOrder = 1,
                CreatedAt = DateTime.UtcNow.AddMonths(-10),
            },
            new AppCategory
            {
                Id = Guid.NewGuid(),
                NameEn = "Facility Hardware & IoT",
                NameAr = "أجهزة الملاعب وإنترنت الأشياء",
                Slug = "facility-hardware",
                Icon = "hardware-gate",
                Description = "Smart turnstiles, pitch floodlights, and automated gate controllers",
                SortOrder = 2,
                CreatedAt = DateTime.UtcNow.AddMonths(-10),
            },
            new AppCategory
            {
                Id = Guid.NewGuid(),
                NameEn = "Training & Athlete Performance",
                NameAr = "التدريب وتطوير الناشئين",
                Slug = "training-performance",
                Icon = "athlete-run",
                Description = "Drills libraries, physical performance testing, and tactical briefs",
                SortOrder = 3,
                CreatedAt = DateTime.UtcNow.AddMonths(-10),
            },
        };

        foreach (var cat in categories)
        {
            if (
                !await context
                    .AppCategories.IgnoreQueryFilters()
                    .AnyAsync(c => c.Slug == cat.Slug, ct)
            )
            {
                await context.AppCategories.AddAsync(cat, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        // 4. Category Mappings
        var tacticsCat = await context
            .AppCategories.IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.Slug == "analytics-tactics", ct);
        if (tacticsCat != null)
        {
            if (
                !await context
                    .AppCategoryMappings.IgnoreQueryFilters()
                    .AnyAsync(
                        m =>
                            m.AppListingId == DevSeedConstants.PitchHeatmapAppId
                            && m.AppCategoryId == tacticsCat.Id,
                        ct
                    )
            )
            {
                await context.AppCategoryMappings.AddAsync(
                    new AppCategoryMapping
                    {
                        Id = Guid.NewGuid(),
                        AppListingId = DevSeedConstants.PitchHeatmapAppId,
                        AppCategoryId = tacticsCat.Id,
                        CreatedAt = DateTime.UtcNow.AddMonths(-6),
                    },
                    ct
                );
            }

            if (
                !await context
                    .AppCategoryMappings.IgnoreQueryFilters()
                    .AnyAsync(
                        m =>
                            m.AppListingId == DevSeedConstants.TacticsBoardAppId
                            && m.AppCategoryId == tacticsCat.Id,
                        ct
                    )
            )
            {
                await context.AppCategoryMappings.AddAsync(
                    new AppCategoryMapping
                    {
                        Id = Guid.NewGuid(),
                        AppListingId = DevSeedConstants.TacticsBoardAppId,
                        AppCategoryId = tacticsCat.Id,
                        CreatedAt = DateTime.UtcNow.AddMonths(-6),
                    },
                    ct
                );
            }
            await context.SaveChangesAsync(ct);
        }

        // 5. App Submissions Pipeline
        var submissions = new[]
        {
            new AppSubmission
            {
                Id = Guid.NewGuid(),
                AppListingId = DevSeedConstants.PitchHeatmapAppId,
                PluginVersionId = Guid.NewGuid(),
                Status = SubmissionStatus.Approved,
                SubmittedAt = DateTime.UtcNow.AddMonths(-3),
                ReviewedAt = DateTime.UtcNow.AddMonths(-3),
                CreatedAt = DateTime.UtcNow.AddMonths(-3),
            },
            new AppSubmission
            {
                Id = Guid.NewGuid(),
                AppListingId = DevSeedConstants.TacticsBoardAppId,
                PluginVersionId = Guid.NewGuid(),
                Status = SubmissionStatus.InManualReview,
                SubmittedAt = DateTime.UtcNow.AddDays(-2),
                ReviewedAt = null,
                CreatedAt = DateTime.UtcNow.AddDays(-2),
            },
        };

        foreach (var sub in submissions)
        {
            if (
                !await context
                    .AppSubmissions.IgnoreQueryFilters()
                    .AnyAsync(s => s.AppListingId == sub.AppListingId && s.Status == sub.Status, ct)
            )
            {
                await context.AppSubmissions.AddAsync(sub, ct);
            }
        }
        await context.SaveChangesAsync(ct);

        logger.LogInformation("Marketplace dev data seeding complete ✅");
    }
}
