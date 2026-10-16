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

        // ── 4. Tier 2 Tenant Plans & Feature Definitions ──────────────────────
        await SeedTier2PlansAndFeaturesAsync(context, logger, ct);

        // ── 5. Tier 2 User Subscriptions ──────────────────────────────────────
        await SeedUserSubscriptionsAsync(context, logger, ct);

        // ── 6. Tenant Payment Gateways ────────────────────────────────────────
        await SeedTenantPaymentGatewaysAsync(context, logger, ct);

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
                .IgnoreQueryFilters()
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
        var features = await context.Features.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct);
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
            .IgnoreQueryFilters()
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
            if (!await context.PlatformLeads.IgnoreQueryFilters().AnyAsync(l => l.Email == lead.Email, ct))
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

    private static async Task SeedTier2PlansAndFeaturesAsync(
        EntitlementsDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        if (await context.TenantPlans.IgnoreQueryFilters().AnyAsync(ct))
        {
            return;
        }

        // 1. Feature Definitions
        var pitchBooking = new TenantFeatureDefinition
        {
            Id = Guid.NewGuid(),
            TenantId = DevSeedConstants.AhlyTenantId,
            Key = "venue.pitch_booking",
            DisplayNameEn = "Online Pitch & Court Booking",
            DisplayNameAr = "حجز الملاعب إلكترونياً",
            ValueType = FeatureValueType.Boolean,
            DefaultValue = "true",
            Category = "Venue",
            SortOrder = 1,
            CreatedAt = DateTime.UtcNow.AddMonths(-8)
        };

        var analyticsHeatmaps = new TenantFeatureDefinition
        {
            Id = Guid.NewGuid(),
            TenantId = DevSeedConstants.AhlyTenantId,
            Key = "analytics.heatmaps",
            DisplayNameEn = "Player Heatmaps & Tracking",
            DisplayNameAr = "الخرائط الحرارية للاعبين",
            ValueType = FeatureValueType.Boolean,
            DefaultValue = "false",
            Category = "Analytics",
            SortOrder = 2,
            CreatedAt = DateTime.UtcNow.AddMonths(-8)
        };

        var falconPadel = new TenantFeatureDefinition
        {
            Id = Guid.NewGuid(),
            TenantId = DevSeedConstants.FalconTenantId,
            Key = "venue.padel_priority",
            DisplayNameEn = "Priority Padel Court Booking",
            DisplayNameAr = "أولوية حجز ملاعب البادل",
            ValueType = FeatureValueType.Boolean,
            DefaultValue = "true",
            Category = "Venue",
            SortOrder = 1,
            CreatedAt = DateTime.UtcNow.AddMonths(-8)
        };

        await context.TenantFeatureDefinitions.AddRangeAsync([pitchBooking, analyticsHeatmaps, falconPadel], ct);
        await context.SaveChangesAsync(ct);

        // 2. Tenant Plans
        var ahlyProPlan = new TenantPlan
        {
            Id = new("52df5c32-b7a1-4328-9844-42b78b056157"),
            TenantId = DevSeedConstants.AhlyTenantId,
            Name = "Academy Pro Annual",
            DisplayNameEn = "Academy Annual Pro",
            DisplayNameAr = "اشتراك الأكاديمية السنوي المتقدم",
            Status = PlanStatus.Published,
            IsPublic = true,
            MaxUsers = 5,
            AllowMonthly = true,
            AllowYearly = true,
            AllowTrial = true,
            TrialDays = 14,
            IsSelfServiceEnabled = true,
            CreatedAt = DateTime.UtcNow.AddMonths(-6)
        };

        var ahlyYouthPlan = new TenantPlan
        {
            Id = new("a1f1e9c2-5e69-4250-93bf-474cbe1f1bcf"),
            TenantId = DevSeedConstants.AhlyTenantId,
            Name = "Youth Academy Starter",
            DisplayNameEn = "Youth Academy Starter",
            DisplayNameAr = "اشتراك براعم الأكاديمية الأساسي",
            Status = PlanStatus.Published,
            IsPublic = true,
            MaxUsers = 1,
            AllowMonthly = true,
            AllowYearly = false,
            AllowTrial = true,
            TrialDays = 7,
            IsSelfServiceEnabled = true,
            CreatedAt = DateTime.UtcNow.AddMonths(-6)
        };

        var falconProPlan = new TenantPlan
        {
            Id = new("e8b15d9a-5b1b-4171-8bc6-df9195b0f4ef"),
            TenantId = DevSeedConstants.FalconTenantId,
            Name = "Falcon Pro Racquet",
            DisplayNameEn = "Falcon Pro Tennis & Padel",
            DisplayNameAr = "اشتراك فالكون الماسي للبادل والتنس",
            Status = PlanStatus.Published,
            IsPublic = true,
            MaxUsers = 2,
            AllowMonthly = true,
            AllowYearly = true,
            AllowTrial = true,
            TrialDays = 14,
            IsSelfServiceEnabled = true,
            CreatedAt = DateTime.UtcNow.AddMonths(-6)
        };

        await context.TenantPlans.AddRangeAsync([ahlyProPlan, ahlyYouthPlan, falconProPlan], ct);
        await context.SaveChangesAsync(ct);

        // 3. Plan Prices
        var prices = new List<TenantPlanPrice>
        {
            new()
            {
                Id = Guid.NewGuid(),
                TenantPlanId = ahlyProPlan.Id,
                Currency = "EGP",
                BillingCycle = PlanBillingCycle.Yearly,
                Amount = 12000m,
                CreatedAt = ahlyProPlan.CreatedAt
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantPlanId = ahlyYouthPlan.Id,
                Currency = "EGP",
                BillingCycle = PlanBillingCycle.Monthly,
                Amount = 1500m,
                CreatedAt = ahlyYouthPlan.CreatedAt
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantPlanId = falconProPlan.Id,
                Currency = "AED",
                BillingCycle = PlanBillingCycle.Monthly,
                Amount = 950m,
                CreatedAt = falconProPlan.CreatedAt
            }
        };

        await context.TenantPlanPrices.AddRangeAsync(prices, ct);

        // 4. Plan Features Pivot
        var planFeatures = new List<TenantPlanFeature>
        {
            new()
            {
                Id = Guid.NewGuid(),
                TenantPlanId = ahlyProPlan.Id,
                TenantFeatureDefinitionId = pitchBooking.Id,
                Value = "true"
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantPlanId = ahlyProPlan.Id,
                TenantFeatureDefinitionId = analyticsHeatmaps.Id,
                Value = "true"
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantPlanId = ahlyYouthPlan.Id,
                TenantFeatureDefinitionId = pitchBooking.Id,
                Value = "true"
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantPlanId = falconProPlan.Id,
                TenantFeatureDefinitionId = falconPadel.Id,
                Value = "true"
            }
        };

        await context.TenantPlanFeatures.AddRangeAsync(planFeatures, ct);
        await context.SaveChangesAsync(ct);
        logger.LogInformation("Seeded Tier 2 Tenant Plans, Prices, and Feature Definitions");
    }

    private static async Task SeedUserSubscriptionsAsync(
        EntitlementsDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        if (await context.UserSubscriptions.IgnoreQueryFilters().AnyAsync(ct))
        {
            return;
        }

        var ahlyYouthPlan = await context.TenantPlans.IgnoreQueryFilters().FirstOrDefaultAsync(p => p.Id == new Guid("a1f1e9c2-5e69-4250-93bf-474cbe1f1bcf"), ct);
        var ahlyProPlan = await context.TenantPlans.IgnoreQueryFilters().FirstOrDefaultAsync(p => p.Id == new Guid("52df5c32-b7a1-4328-9844-42b78b056157"), ct);
        var falconPlan = await context.TenantPlans.IgnoreQueryFilters().FirstOrDefaultAsync(p => p.Id == new Guid("e8b15d9a-5b1b-4171-8bc6-df9195b0f4ef"), ct);

        if (ahlyYouthPlan == null || ahlyProPlan == null || falconPlan == null)
        {
            return;
        }

        var subs = new List<UserSubscription>
        {
            new()
            {
                Id = Guid.NewGuid(),
                UserId = DevSeedConstants.AthleteOmarPartyId,
                TenantId = DevSeedConstants.AhlyTenantId,
                TenantPlanId = ahlyYouthPlan.Id,
                Status = UserSubscriptionStatus.Active,
                StartedAt = DateTime.UtcNow.AddMonths(-2),
                ExpiresAt = DateTime.UtcNow.AddMonths(10),
                CreatedAt = DateTime.UtcNow.AddMonths(-2)
            },
            new()
            {
                Id = Guid.NewGuid(),
                UserId = DevSeedConstants.CoachTarekPartyId,
                TenantId = DevSeedConstants.AhlyTenantId,
                TenantPlanId = ahlyProPlan.Id,
                Status = UserSubscriptionStatus.Active,
                StartedAt = DateTime.UtcNow.AddMonths(-5),
                ExpiresAt = DateTime.UtcNow.AddMonths(7),
                CreatedAt = DateTime.UtcNow.AddMonths(-5)
            },
            new()
            {
                Id = Guid.NewGuid(),
                UserId = DevSeedConstants.PhysioSarahPartyId,
                TenantId = DevSeedConstants.FalconTenantId,
                TenantPlanId = falconPlan.Id,
                Status = UserSubscriptionStatus.Active,
                StartedAt = DateTime.UtcNow.AddMonths(-3),
                ExpiresAt = DateTime.UtcNow.AddMonths(9),
                CreatedAt = DateTime.UtcNow.AddMonths(-3)
            }
        };

        await context.UserSubscriptions.AddRangeAsync(subs, ct);
        await context.SaveChangesAsync(ct);
        logger.LogInformation("Seeded {Count} Tier 2 User Subscriptions", subs.Count);
    }

    private static async Task SeedTenantPaymentGatewaysAsync(
        EntitlementsDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        if (await context.TenantPaymentGateways.IgnoreQueryFilters().AnyAsync(ct))
        {
            return;
        }

        var gateways = new List<TenantPaymentGateway>
        {
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.AhlyTenantId,
                Gateway = PaymentGatewayType.Paymob,
                DisplayLabel = "Al Ahly Paymob Corporate Gateway",
                MerchantId = "MID_AHLY_PAYMOB_2026",
                EncryptedApiKey = "dev_encrypted_paymob_api_key_dummy",
                EncryptedSecretKey = "dev_encrypted_paymob_secret_key_dummy",
                IsEnabled = true,
                IsDefault = true,
                IsTestMode = true,
                IsVerified = true,
                LastVerifiedAt = DateTime.UtcNow.AddDays(-1),
                CreatedAt = DateTime.UtcNow.AddMonths(-6)
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.FalconTenantId,
                Gateway = PaymentGatewayType.Stripe,
                DisplayLabel = "Falcon Stripe Connect",
                MerchantId = "acct_falcon_uae_123456",
                EncryptedApiKey = "dev_encrypted_stripe_pk_dummy",
                EncryptedSecretKey = "dev_encrypted_stripe_sk_dummy",
                IsEnabled = true,
                IsDefault = true,
                IsTestMode = true,
                IsVerified = true,
                LastVerifiedAt = DateTime.UtcNow.AddDays(-2),
                CreatedAt = DateTime.UtcNow.AddMonths(-6)
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.CityTenantId,
                Gateway = PaymentGatewayType.Paymob,
                DisplayLabel = "City FC Paymob Gateway",
                MerchantId = "MID_CITY_PAYMOB_9876",
                EncryptedApiKey = "dev_encrypted_paymob_city_key_dummy",
                EncryptedSecretKey = "dev_encrypted_paymob_city_secret_dummy",
                IsEnabled = true,
                IsDefault = true,
                IsTestMode = true,
                IsVerified = true,
                LastVerifiedAt = DateTime.UtcNow.AddDays(-3),
                CreatedAt = DateTime.UtcNow.AddMonths(-4)
            }
        };

        await context.TenantPaymentGateways.AddRangeAsync(gateways, ct);
        await context.SaveChangesAsync(ct);
        logger.LogInformation("Seeded {Count} Tenant Payment Gateways", gateways.Count);
    }
}
