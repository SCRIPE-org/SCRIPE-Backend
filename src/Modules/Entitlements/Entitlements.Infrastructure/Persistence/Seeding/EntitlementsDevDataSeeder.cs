using Core.Domain.Enums;
using Core.Infrastructure.Architecture;
using Entitlements.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Persistence.Seeding;

/// <summary>
/// Development data seeder for Entitlements module.
/// Seeds tenant edition subscriptions, feature overrides, and CRM platform leads.
/// </summary>
public class EntitlementsDevDataSeeder : IModuleDevDataSeeder
{
    public string ModuleName => "Entitlements";
    public int Order => 20;

    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("EntitlementsDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<EntitlementsDbContext>();

        // ── 1. Tenant Subscriptions ───────────────────────────────────────────
        await SeedTenantSubscriptionsAsync(context, logger, ct);

        // ── 2. Tenant Feature Overrides ───────────────────────────────────────
        await SeedTenantFeatureOverridesAsync(context, logger, ct);

        // ── 3. CRM Platform Leads ─────────────────────────────────────────────
        await SeedPlatformLeadsAsync(context, logger, ct);

        logger.LogInformation("Entitlements dev test data seeding completed successfully ✅");
    }

    private static async Task SeedTenantSubscriptionsAsync(
        EntitlementsDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var editions = await context.Editions.AsNoTracking().ToListAsync(ct);
        if (editions.Count == 0)
        {
            logger.LogWarning("No editions found in database. Tenant subscriptions cannot be seeded.");
            return;
        }

        var enterpriseEdition = editions.FirstOrDefault(e => e.Name.Contains("enterprise", StringComparison.OrdinalIgnoreCase)) ?? editions.First();
        var ultraEdition = editions.FirstOrDefault(e => e.Name.Contains("ultra", StringComparison.OrdinalIgnoreCase)) ?? editions.First();
        var proEdition = editions.FirstOrDefault(e => e.Name.Contains("pro", StringComparison.OrdinalIgnoreCase)) ?? editions.First();
        var freeEdition = editions.FirstOrDefault(e => e.Name.Contains("free", StringComparison.OrdinalIgnoreCase)) ?? editions.Last();

        var subscriptions = new[]
        {
            new
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                EditionId = enterpriseEdition.Id,
                Type = SubscriptionType.Yearly,
                Status = SubscriptionStatus.Active,
                StartDate = DateTime.UtcNow.AddMonths(-6),
                EndDate = (DateTime?)DateTime.UtcNow.AddMonths(6)
            },
            new
            {
                TenantId = DevSeedConstants.CityTenantId,
                EditionId = proEdition.Id,
                Type = SubscriptionType.Monthly,
                Status = SubscriptionStatus.Active,
                StartDate = DateTime.UtcNow.AddMonths(-3),
                EndDate = (DateTime?)DateTime.UtcNow.AddMonths(1)
            },
            new
            {
                TenantId = DevSeedConstants.FalconTenantId,
                EditionId = ultraEdition.Id,
                Type = SubscriptionType.Yearly,
                Status = SubscriptionStatus.Active,
                StartDate = DateTime.UtcNow.AddMonths(-4),
                EndDate = (DateTime?)DateTime.UtcNow.AddMonths(8)
            },
            new
            {
                TenantId = DevSeedConstants.ApexTenantId,
                EditionId = proEdition.Id,
                Type = SubscriptionType.Trial,
                Status = SubscriptionStatus.Trialing,
                StartDate = DateTime.UtcNow.AddDays(-10),
                EndDate = (DateTime?)DateTime.UtcNow.AddDays(4)
            },
            new
            {
                TenantId = DevSeedConstants.CommunityTenantId,
                EditionId = freeEdition.Id,
                Type = SubscriptionType.Free,
                Status = SubscriptionStatus.Active,
                StartDate = DateTime.UtcNow.AddMonths(-5),
                EndDate = (DateTime?)null
            }
        };

        foreach (var sub in subscriptions)
        {
            var existing = await context.TenantSubscriptions
                .FirstOrDefaultAsync(s => s.TenantId == sub.TenantId, ct);

            if (existing == null)
            {
                var newSub = new TenantSubscription
                {
                    Id = Guid.NewGuid(),
                    TenantId = sub.TenantId,
                    EditionId = sub.EditionId,
                    Type = sub.Type,
                    Status = sub.Status,
                    StartDate = sub.StartDate,
                    EndDate = sub.EndDate,
                    TrialEndsAt = sub.Status == SubscriptionStatus.Trialing ? sub.EndDate : null,
                    CreatedAt = sub.StartDate
                };
                await context.TenantSubscriptions.AddAsync(newSub, ct);
                logger.LogInformation("Seeded Subscription: Tenant {TenantId} -> Edition {EditionId} ({Status})", sub.TenantId, sub.EditionId, sub.Status);
            }
        }

        await context.SaveChangesAsync(ct);
    }

    private static async Task SeedTenantFeatureOverridesAsync(
        EntitlementsDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var features = await context.Features.AsNoTracking().ToListAsync(ct);
        if (features.Count == 0) return;

        var maxResourceFeature = features.FirstOrDefault(f =>
            f.ValueType == FeatureValueType.Numeric &&
            (f.Name.Contains("resource", StringComparison.OrdinalIgnoreCase) ||
             f.Name.Contains("facility", StringComparison.OrdinalIgnoreCase)));

        if (maxResourceFeature == null)
        {
            logger.LogWarning("No numeric resource or facility feature exists; tenant feature override was not seeded.");
            return;
        }

        var existingOverride = await context.TenantFeatureOverrides
            .FirstOrDefaultAsync(o => o.TenantId == DevSeedConstants.AhlyTenantId && o.FeatureId == maxResourceFeature.Id, ct);

        if (existingOverride == null)
        {
            await context.TenantFeatureOverrides.AddAsync(new TenantFeatureOverride
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.AhlyTenantId,
                FeatureId = maxResourceFeature.Id,
                Value = "50",
                Reason = "Enterprise VIP campus multi-pitch expansion quota",
                CreatedAt = DateTime.UtcNow.AddMonths(-2)
            }, ct);
            await context.SaveChangesAsync(ct);
            logger.LogInformation("Seeded Feature Override for Ahly Tenant on feature {FeatureName}", maxResourceFeature.Name);
        }
    }

    private static async Task SeedPlatformLeadsAsync(
        EntitlementsDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        var sampleLeads = new[]
        {
            new
            {
                Email = "carlos@rm-academy.example",
                ContactName = "Carlos Rodriguez",
                CompanyName = "Real Madrid Academy Middle East",
                Phone = "+971501234567",
                Status = LeadStatus.Qualified,
                Source = LeadSource.Website
            },
            new
            {
                Email = "khalid@doharacquet.example",
                ContactName = "Sheikh Khalid Al-Thani",
                CompanyName = "Doha Racquet & Squash Club",
                Phone = "+97455123456",
                Status = LeadStatus.Contacted,
                Source = LeadSource.Website
            },
            new
            {
                Email = "fahad@riyadhswim.example",
                ContactName = "Dr. Fahad Al-Otaibi",
                CompanyName = "Riyadh Olympic Swim Hub",
                Phone = "+966509876543",
                Status = LeadStatus.Contacted,
                Source = LeadSource.Website
            },
            new
            {
                Email = "mahmoud@cairosporting.example",
                ContactName = "Mahmoud Hassan",
                CompanyName = "Cairo Sporting Club Expansion",
                Phone = "+201012345678",
                Status = LeadStatus.New,
                Source = LeadSource.Website
            },
            new
            {
                Email = "karim@dubai-padel.example",
                ContactName = "Karim Benzema Pro Academy",
                CompanyName = "Dubai Padel League Enterprise",
                Phone = "+971529998877",
                Status = LeadStatus.Qualified,
                Source = LeadSource.Website
            }
        };

        foreach (var lead in sampleLeads)
        {
            if (!await context.PlatformLeads.AnyAsync(l => l.Email == lead.Email, ct))
            {
                await context.PlatformLeads.AddAsync(new PlatformLead
                {
                    Id = Guid.NewGuid(),
                    ContactName = lead.ContactName,
                    Email = lead.Email,
                    Phone = lead.Phone,
                    CompanyName = lead.CompanyName,
                    Status = lead.Status,
                    Source = lead.Source,
                    CreatedAt = DateTime.UtcNow.AddDays(-15)
                }, ct);
            }
        }

        await context.SaveChangesAsync(ct);
        logger.LogInformation("Seeded realistic CRM platform leads for sales pipeline demo");
    }
}
