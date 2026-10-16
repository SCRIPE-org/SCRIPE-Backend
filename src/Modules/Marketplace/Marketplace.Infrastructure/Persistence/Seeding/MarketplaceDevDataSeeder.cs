using Core.Infrastructure.Architecture;
using Marketplace.Domain.Entities;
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
        var logger = serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("MarketplaceDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<MarketplaceDbContext>();

        // 1. Developer Profile (Scripe Labs)
        var devProfile = await context.DeveloperProfiles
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
                Bio = "Official sports analytics, match intelligence, and computer vision add-ons for the SCRIPE OS.",
                IsVerified = true,
                StripeConnectAccountId = "acct_dev_scripe_labs_9988",
                CommissionRateOverride = 0.15m,
                CreatedAt = DateTime.UtcNow.AddMonths(-10)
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
                ActiveInstalls = 95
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
                ActiveInstalls = 210
            }
        };

        foreach (var ac in appConfigs)
        {
            var listing = await context.AppListings.FirstOrDefaultAsync(l => l.Id == ac.Id, ct);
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
                    CreatedAt = DateTime.UtcNow.AddMonths(-6)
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
                    Content = "We run this on pitch 1 recordings. The heatmaps and pressing reports save our technical staff hours.",
                    CreatedAt = DateTime.UtcNow.AddMonths(-2)
                };
                await context.AppReviews.AddAsync(review, ct);
                await context.SaveChangesAsync(ct);
            }
        }

        logger.LogInformation("Marketplace dev data seeding complete ✅");
    }
}
