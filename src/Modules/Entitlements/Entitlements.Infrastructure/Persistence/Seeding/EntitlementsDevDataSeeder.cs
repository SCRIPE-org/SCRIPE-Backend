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
public partial class EntitlementsDevDataSeeder : IModuleDevDataSeeder
{
    public string ModuleName => "Entitlements";
    public int Order => 20;

    public async Task SeedDevAsync(IServiceProvider serviceProvider, CancellationToken ct = default)
    {
        var logger = serviceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("EntitlementsDevDataSeeder");
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<EntitlementsDbContext>();

        // ── 1. Tenant Subscriptions ───────────────────────────────────────────
        await SeedTenantSubscriptionsAsync(context, logger, ct);

        // ── 2. Tenant Feature Overrides ───────────────────────────────────────
        await SeedTenantFeatureOverridesAsync(context, logger, ct);

        // ── 3. Dev Quota Counters (Edition + Overrides) ───────────────────────
        await SeedDevQuotaCountersAsync(context, scope.ServiceProvider, logger, ct);

        // ── 3. Tier 2 Tenant Plans & Feature Definitions ──────────────────────
        await SeedTier2PlansAndFeaturesAsync(context, logger, ct);

        // ── 5. Tier 2 Customer Account Subscriptions ──────────────────────────────────────
        await SeedCustomerAccountSubscriptionsAsync(context, logger, ct);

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
        var editions = await context
            .Editions.Where(e => !e.IsDeleted && !e.IsRetired)
            .AsNoTracking()
            .ToListAsync(ct);
        if (editions.Count == 0)
        {
            editions = await context
                .Editions.Where(e => !e.IsDeleted)
                .AsNoTracking()
                .ToListAsync(ct);
        }

        if (editions.Count == 0)
        {
            logger.LogWarning(
                "No editions found in database. Tenant subscriptions cannot be seeded."
            );
            return;
        }

        var enterpriseEdition =
            editions.FirstOrDefault(e =>
                e.Name.Equals("sports-enterprise", StringComparison.OrdinalIgnoreCase)
            )
            ?? editions.FirstOrDefault(e =>
                e.Name.Contains("enterprise", StringComparison.OrdinalIgnoreCase)
            )
            ?? editions.First();
        var ultraEdition =
            editions.FirstOrDefault(e =>
                e.Name.Equals("sports-ultra", StringComparison.OrdinalIgnoreCase)
            )
            ?? editions.FirstOrDefault(e =>
                e.Name.Contains("ultra", StringComparison.OrdinalIgnoreCase)
            )
            ?? editions.First();
        var proEdition =
            editions.FirstOrDefault(e =>
                e.Name.Equals("sports-pro", StringComparison.OrdinalIgnoreCase)
            )
            ?? editions.FirstOrDefault(e =>
                e.Name.Contains("pro", StringComparison.OrdinalIgnoreCase)
            )
            ?? editions.First();
        var freeEdition =
            editions.FirstOrDefault(e =>
                e.Name.Equals("sports-starter", StringComparison.OrdinalIgnoreCase)
            )
            ?? editions.FirstOrDefault(e =>
                e.Name.Contains("starter", StringComparison.OrdinalIgnoreCase)
                || e.Name.Contains("free", StringComparison.OrdinalIgnoreCase)
            )
            ?? editions.First();

        var subscriptions = new[]
        {
            new
            {
                TenantId = DevSeedConstants.AhlyTenantId,
                EditionId = enterpriseEdition.Id,
                Type = SubscriptionType.Yearly,
                Status = SubscriptionStatus.Active,
                StartDate = DateTime.UtcNow.AddMonths(-6),
                EndDate = (DateTime?)DateTime.UtcNow.AddMonths(6),
            },
            new
            {
                TenantId = DevSeedConstants.CityTenantId,
                EditionId = proEdition.Id,
                Type = SubscriptionType.Monthly,
                Status = SubscriptionStatus.Active,
                StartDate = DateTime.UtcNow.AddMonths(-3),
                EndDate = (DateTime?)DateTime.UtcNow.AddMonths(1),
            },
            new
            {
                TenantId = DevSeedConstants.FalconTenantId,
                EditionId = ultraEdition.Id,
                Type = SubscriptionType.Yearly,
                Status = SubscriptionStatus.Active,
                StartDate = DateTime.UtcNow.AddMonths(-4),
                EndDate = (DateTime?)DateTime.UtcNow.AddMonths(8),
            },
            new
            {
                TenantId = DevSeedConstants.ApexTenantId,
                EditionId = proEdition.Id,
                Type = SubscriptionType.Trial,
                Status = SubscriptionStatus.Trialing,
                StartDate = DateTime.UtcNow.AddDays(-10),
                EndDate = (DateTime?)DateTime.UtcNow.AddDays(4),
            },
            new
            {
                TenantId = DevSeedConstants.CommunityTenantId,
                EditionId = freeEdition.Id,
                Type = SubscriptionType.Free,
                Status = SubscriptionStatus.Active,
                StartDate = DateTime.UtcNow.AddMonths(-5),
                EndDate = (DateTime?)null,
            },
            new
            {
                TenantId = DevSeedConstants.ArabContractorsTenantId,
                EditionId = enterpriseEdition.Id,
                Type = SubscriptionType.Yearly,
                Status = SubscriptionStatus.Active,
                StartDate = DateTime.UtcNow.AddMonths(-6),
                EndDate = (DateTime?)DateTime.UtcNow.AddMonths(6),
            },
        };

        foreach (var sub in subscriptions)
        {
            var existing = await context
                .TenantSubscriptions.IgnoreQueryFilters()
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
                    CreatedAt = sub.StartDate,
                };
                await context.TenantSubscriptions.AddAsync(newSub, ct);
                logger.LogInformation(
                    "Seeded Subscription: Tenant {TenantId} -> Edition {EditionId} ({Status})",
                    sub.TenantId,
                    sub.EditionId,
                    sub.Status
                );
            }
            else if (existing.EditionId != sub.EditionId || existing.IsDeleted)
            {
                existing.EditionId = sub.EditionId;
                existing.Type = sub.Type;
                existing.Status = sub.Status;
                existing.IsDeleted = false;
                existing.DeletedAt = null;
                logger.LogInformation(
                    "Updated Subscription: Tenant {TenantId} -> Edition {EditionId} ({Status})",
                    sub.TenantId,
                    sub.EditionId,
                    sub.Status
                );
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
        var features = await context
            .Features.IgnoreQueryFilters()
            .Where(f => !f.IsDeleted)
            .AsNoTracking()
            .ToListAsync(ct);
        if (features.Count == 0)
            return;

        var hasChanges = false;

        var maxResourceFeature = features.FirstOrDefault(f =>
            f.ValueType == FeatureValueType.Numeric
            && (
                f.Name.Contains("resource", StringComparison.OrdinalIgnoreCase)
                || f.Name.Contains("facility", StringComparison.OrdinalIgnoreCase)
            )
        );

        if (maxResourceFeature == null)
        {
            logger.LogWarning(
                "No numeric resource or facility feature exists; Venue resource override was not seeded."
            );
        }
        else
        {
            var existingOverride = await context
                .TenantFeatureOverrides.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    o =>
                        o.TenantId == DevSeedConstants.AhlyTenantId
                        && o.FeatureId == maxResourceFeature.Id,
                    ct
                );

            if (existingOverride == null)
            {
                await context.TenantFeatureOverrides.AddAsync(
                    new TenantFeatureOverride
                    {
                        Id = Guid.NewGuid(),
                        TenantId = DevSeedConstants.AhlyTenantId,
                        FeatureId = maxResourceFeature.Id,
                        Value = "50",
                        Reason = "Enterprise VIP campus multi-pitch expansion quota",
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow.AddMonths(-2),
                    },
                    ct
                );
                hasChanges = true;
                logger.LogInformation(
                    "Seeded Feature Override for Ahly Tenant on feature {FeatureName}",
                    maxResourceFeature.Name
                );
            }
            else if (existingOverride.IsDeleted)
            {
                existingOverride.IsDeleted = false;
                existingOverride.DeletedAt = null;
                existingOverride.IsActive = true;
                hasChanges = true;
            }
        }

        var maxApiKeysFeature = features.FirstOrDefault(f =>
            f.Name.Equals("Integrations.ApiKeys.MaxPerTenant", StringComparison.OrdinalIgnoreCase)
        );

        if (maxApiKeysFeature != null)
        {
            var existingApiKeysOverride = await context
                .TenantFeatureOverrides.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    o =>
                        o.TenantId == DevSeedConstants.AhlyTenantId
                        && o.FeatureId == maxApiKeysFeature.Id,
                    ct
                );

            if (existingApiKeysOverride == null)
            {
                await context.TenantFeatureOverrides.AddAsync(
                    new TenantFeatureOverride
                    {
                        Id = Guid.NewGuid(),
                        TenantId = DevSeedConstants.AhlyTenantId,
                        FeatureId = maxApiKeysFeature.Id,
                        Value = "10",
                        Reason =
                            "Dev enterprise PAT quota override for /account/integrations and /account/plan verification",
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow.AddMonths(-1),
                    },
                    ct
                );
                hasChanges = true;
                logger.LogInformation(
                    "Seeded PAT Feature Override for Ahly Tenant on {FeatureName} = 10",
                    maxApiKeysFeature.Name
                );
            }
            else if (existingApiKeysOverride.IsDeleted)
            {
                existingApiKeysOverride.IsDeleted = false;
                existingApiKeysOverride.DeletedAt = null;
                existingApiKeysOverride.IsActive = true;
                hasChanges = true;
            }
        }

        // Soft-delete any leftover diagnostic or interrupted QA E2E overrides on CityTenantId so
        // dev seeding restores City cleanly to sports-pro edition defaults (QuotaCounter.Max = 5).
        var staleCityOverrides = await context
            .TenantFeatureOverrides.IgnoreQueryFilters()
            .Where(o => o.TenantId == DevSeedConstants.CityTenantId && !o.IsDeleted)
            .ToListAsync(ct);

        foreach (var stale in staleCityOverrides)
        {
            if (
                stale.Reason is not null
                && (
                    stale.Reason.Contains("diag", StringComparison.OrdinalIgnoreCase)
                    || stale.Reason.Contains("QA Milestone", StringComparison.OrdinalIgnoreCase)
                )
            )
            {
                stale.IsDeleted = true;
                stale.DeletedAt = DateTime.UtcNow;
                hasChanges = true;
                logger.LogInformation(
                    "Soft-deleted leftover diagnostic/E2E Feature Override {OverrideId} on City Tenant (Reason={Reason})",
                    stale.Id,
                    stale.Reason
                );
            }
        }

        if (hasChanges)
            await context.SaveChangesAsync(ct);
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
            CreatedAt = DateTime.UtcNow.AddMonths(-8),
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
            CreatedAt = DateTime.UtcNow.AddMonths(-8),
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
            CreatedAt = DateTime.UtcNow.AddMonths(-8),
        };

        await context.TenantFeatureDefinitions.AddRangeAsync(
            [pitchBooking, analyticsHeatmaps, falconPadel],
            ct
        );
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
            CreatedAt = DateTime.UtcNow.AddMonths(-6),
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
            CreatedAt = DateTime.UtcNow.AddMonths(-6),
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
            CreatedAt = DateTime.UtcNow.AddMonths(-6),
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
                CreatedAt = ahlyProPlan.CreatedAt,
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantPlanId = ahlyYouthPlan.Id,
                Currency = "EGP",
                BillingCycle = PlanBillingCycle.Monthly,
                Amount = 1500m,
                CreatedAt = ahlyYouthPlan.CreatedAt,
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantPlanId = falconProPlan.Id,
                Currency = "AED",
                BillingCycle = PlanBillingCycle.Monthly,
                Amount = 950m,
                CreatedAt = falconProPlan.CreatedAt,
            },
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
                Value = "true",
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantPlanId = ahlyProPlan.Id,
                TenantFeatureDefinitionId = analyticsHeatmaps.Id,
                Value = "true",
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantPlanId = ahlyYouthPlan.Id,
                TenantFeatureDefinitionId = pitchBooking.Id,
                Value = "true",
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantPlanId = falconProPlan.Id,
                TenantFeatureDefinitionId = falconPadel.Id,
                Value = "true",
            },
        };

        await context.TenantPlanFeatures.AddRangeAsync(planFeatures, ct);
        await context.SaveChangesAsync(ct);
        logger.LogInformation("Seeded Tier 2 Tenant Plans, Prices, and Feature Definitions");
    }

    private static async Task SeedCustomerAccountSubscriptionsAsync(
        EntitlementsDbContext context,
        ILogger logger,
        CancellationToken ct
    )
    {
        if (await context.CustomerAccountSubscriptions.IgnoreQueryFilters().AnyAsync(ct))
        {
            return;
        }

        var ahlyYouthPlan = await context
            .TenantPlans.IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.Id == new Guid("a1f1e9c2-5e69-4250-93bf-474cbe1f1bcf"), ct);
        var ahlyProPlan = await context
            .TenantPlans.IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.Id == new Guid("52df5c32-b7a1-4328-9844-42b78b056157"), ct);
        var falconPlan = await context
            .TenantPlans.IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.Id == new Guid("e8b15d9a-5b1b-4171-8bc6-df9195b0f4ef"), ct);

        if (ahlyYouthPlan == null || ahlyProPlan == null || falconPlan == null)
        {
            return;
        }

        var subs = new List<CustomerAccountSubscription>
        {
            new()
            {
                Id = Guid.NewGuid(),
                CustomerAccountId = DevSeedConstants.AthleteOmarContactId,
                TenantId = DevSeedConstants.AhlyTenantId,
                TenantPlanId = ahlyYouthPlan.Id,
                Status = CustomerAccountSubscriptionStatus.Active,
                StartedAt = DateTime.UtcNow.AddMonths(-2),
                ExpiresAt = DateTime.UtcNow.AddMonths(10),
                CreatedAt = DateTime.UtcNow.AddMonths(-2),
            },
            new()
            {
                Id = Guid.NewGuid(),
                CustomerAccountId = DevSeedConstants.CoachTarekContactId,
                TenantId = DevSeedConstants.AhlyTenantId,
                TenantPlanId = ahlyProPlan.Id,
                Status = CustomerAccountSubscriptionStatus.Active,
                StartedAt = DateTime.UtcNow.AddMonths(-5),
                ExpiresAt = DateTime.UtcNow.AddMonths(7),
                CreatedAt = DateTime.UtcNow.AddMonths(-5),
            },
            new()
            {
                Id = Guid.NewGuid(),
                CustomerAccountId = DevSeedConstants.PhysioSarahContactId,
                TenantId = DevSeedConstants.FalconTenantId,
                TenantPlanId = falconPlan.Id,
                Status = CustomerAccountSubscriptionStatus.Active,
                StartedAt = DateTime.UtcNow.AddMonths(-3),
                ExpiresAt = DateTime.UtcNow.AddMonths(9),
                CreatedAt = DateTime.UtcNow.AddMonths(-3),
            },
        };

        await context.CustomerAccountSubscriptions.AddRangeAsync(subs, ct);
        await context.SaveChangesAsync(ct);
        logger.LogInformation("Seeded {Count} Tier 2 Customer Account Subscriptions", subs.Count);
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
                CreatedAt = DateTime.UtcNow.AddMonths(-6),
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
                CreatedAt = DateTime.UtcNow.AddMonths(-6),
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
                CreatedAt = DateTime.UtcNow.AddMonths(-4),
            },
            new()
            {
                Id = Guid.NewGuid(),
                TenantId = DevSeedConstants.ArabContractorsTenantId,
                Gateway = PaymentGatewayType.Paymob,
                DisplayLabel = "Arab Contractors FC Paymob Gateway",
                MerchantId = "MID_ACFC_PAYMOB_2026",
                EncryptedApiKey = "dev_encrypted_paymob_acfc_key_dummy",
                EncryptedSecretKey = "dev_encrypted_paymob_acfc_secret_dummy",
                IsEnabled = true,
                IsDefault = true,
                IsTestMode = true,
                IsVerified = true,
                LastVerifiedAt = DateTime.UtcNow.AddDays(-1),
                CreatedAt = DateTime.UtcNow.AddMonths(-6),
            },
        };

        await context.TenantPaymentGateways.AddRangeAsync(gateways, ct);
        await context.SaveChangesAsync(ct);
        logger.LogInformation("Seeded {Count} Tenant Payment Gateways", gateways.Count);
    }
}
