
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Persistence.Seeding;

/// <summary>
/// Seeds default editions (Free, Standard, Enterprise) on application startup.
/// Uses upsert logic — safe to run multiple times (idempotent).
/// Editions are only created if no editions exist yet.
///
/// Feature names MUST match exactly those in FeatureSeeder.
///
/// ┌──────────────────────────────────────────────────────────────┐
/// │  EDITION TIERS — graduated capabilities                      │
/// │  Free       → trial/evaluation, low quotas, basic modules   │
/// │  Standard   → production use, generous quotas, most features │
/// │  Enterprise → unlimited, all modules, all security           │
/// └──────────────────────────────────────────────────────────────┘
/// </summary>
public static class EditionSeeder
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var editionRepo = scope.ServiceProvider.GetRequiredService<IEditionRepository>();
        var featureRepo = scope.ServiceProvider.GetRequiredService<IFeatureRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IEntitlementsUnitOfWork>();
        var loggerFactory = scope.ServiceProvider.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger("EditionSeeder");

        // Seed default categories first
        var categoryRepo = scope.ServiceProvider.GetRequiredService<IEditionCategoryRepository>();
        var generalCategory = await categoryRepo.GetByNameAsync("general");
        if (generalCategory == null)
        {
            generalCategory = new EditionCategory
            {
                Id = Guid.NewGuid(),
                Name = "general",
                DisplayNameEn = "General",
                DisplayNameAr = "عام",
                SortOrder = 1,
                IsSystem = true,
                IsActive = true
            };
            await categoryRepo.AddAsync(generalCategory);
        }

        var erpCategory = await categoryRepo.GetByNameAsync("erp");
        if (erpCategory == null)
        {
            erpCategory = new EditionCategory
            {
                Id = Guid.NewGuid(),
                Name = "erp",
                DisplayNameEn = "ERP",
                DisplayNameAr = "تخطيط موارد المؤسسات",
                SortOrder = 2,
                IsSystem = true,
                IsActive = true
            };
            await categoryRepo.AddAsync(erpCategory);
        }

        var healthcareCategory = await categoryRepo.GetByNameAsync("healthcare");
        if (healthcareCategory == null)
        {
            healthcareCategory = new EditionCategory
            {
                Id = Guid.NewGuid(),
                Name = "healthcare",
                DisplayNameEn = "Healthcare",
                DisplayNameAr = "الرعاية الصحية",
                SortOrder = 3,
                IsSystem = true,
                IsActive = true
            };
            await categoryRepo.AddAsync(healthcareCategory);
        }
        await unitOfWork.SaveChangesAsync();

        // Only seed if no editions exist
        var (existing, count) = await editionRepo.GetPagedAsync(1, 1, null, true);
        if (count > 0)
        {
            logger.LogInformation("EditionSeeder: Editions already exist, skipping");
            return;
        }

        // Load all features for reference
        var allFeatures = await featureRepo.GetAllAsync();
        var featureByName = allFeatures.Where(f => !f.IsDeleted).ToDictionary(f => f.Name, f => f);

        // ── Seed Free Edition ──
        var freeEdition = CreateEdition(
            "Free",
            "Free",
            "مجاني",
            "Basic free plan with limited features and low quotas. Ideal for trial and evaluation.",
            tierLevel: 0,
            allowMonthly: false,
            allowYearly: false,
            allowLifetime: false,
            allowTrial: false, // Free never needs a trial — it IS the free tier
            GetFreeFeatureValues(featureByName),
            tagline: "Get started for free",
            recommendationLabels: null,
            category: generalCategory
        );

        // ── Seed Standard Edition ──
        var standardEdition = CreateEdition(
            "Standard",
            "Standard",
            "قياسي",
            "Standard plan with generous quotas, full communication suite, and most security features enabled.",
            tierLevel: 1,
            allowMonthly: true,
            allowYearly: true,
            allowLifetime: false, // Lifetime reserved for Enterprise
            allowTrial: true,
            GetStandardFeatureValues(featureByName),
            tagline: "Scale your business",
            recommendationLabels: "[\"Most Popular\"]",
            category: generalCategory
        );

        // ── Seed Enterprise Edition ──
        var enterpriseEdition = CreateEdition(
            "Enterprise",
            "Enterprise",
            "المؤسسات",
            "Full-featured enterprise plan with unlimited quotas, all modules, all security features, and multi-level tenancy.",
            tierLevel: 2,
            allowMonthly: true,
            allowYearly: true,
            allowLifetime: true,
            allowTrial: true,
            GetEnterpriseFeatureValues(featureByName),
            tagline: "Unlimited power for enterprises",
            recommendationLabels: "[\"Best Value\"]",
            category: generalCategory
        );

        await editionRepo.AddAsync(freeEdition);
        await editionRepo.AddAsync(standardEdition);
        await editionRepo.AddAsync(enterpriseEdition);
        await unitOfWork.SaveChangesAsync();

        // Set fallback editions: Standard & Enterprise → Free
        standardEdition.FallbackEditionId = freeEdition.Id;
        enterpriseEdition.FallbackEditionId = freeEdition.Id;
        await unitOfWork.SaveChangesAsync();

        // ── Seed Base Prices (USD) ──
        // Free edition: no price records (absence = free)
        // Standard edition: competitive SaaS pricing
        // Enterprise edition: premium pricing with yearly savings
        var priceRepo = scope.ServiceProvider.GetRequiredService<IEditionPriceRepository>();

        var standardPrices = new List<EditionPrice>
        {
            new()
            {
                Id = Guid.NewGuid(),
                EditionId = standardEdition.Id,
                Currency = Currency.USD,
                BillingCycle = BillingCycle.Monthly,
                Amount = 49.00m,
            },
            new()
            {
                Id = Guid.NewGuid(),
                EditionId = standardEdition.Id,
                Currency = Currency.USD,
                BillingCycle = BillingCycle.Yearly,
                Amount = 490.00m,
            },
            new()
            {
                Id = Guid.NewGuid(),
                EditionId = standardEdition.Id,
                Currency = Currency.USD,
                BillingCycle = BillingCycle.Lifetime,
                Amount = 990.00m,
            },
            // EUR pricing
            new()
            {
                Id = Guid.NewGuid(),
                EditionId = standardEdition.Id,
                Currency = Currency.EUR,
                BillingCycle = BillingCycle.Monthly,
                Amount = 45.00m,
            },
            new()
            {
                Id = Guid.NewGuid(),
                EditionId = standardEdition.Id,
                Currency = Currency.EUR,
                BillingCycle = BillingCycle.Yearly,
                Amount = 450.00m,
            },
            new()
            {
                Id = Guid.NewGuid(),
                EditionId = standardEdition.Id,
                Currency = Currency.EUR,
                BillingCycle = BillingCycle.Lifetime,
                Amount = 910.00m,
            },
            // SAR pricing
            new()
            {
                Id = Guid.NewGuid(),
                EditionId = standardEdition.Id,
                Currency = Currency.SAR,
                BillingCycle = BillingCycle.Monthly,
                Amount = 184.00m,
            },
            new()
            {
                Id = Guid.NewGuid(),
                EditionId = standardEdition.Id,
                Currency = Currency.SAR,
                BillingCycle = BillingCycle.Yearly,
                Amount = 1840.00m,
            },
            new()
            {
                Id = Guid.NewGuid(),
                EditionId = standardEdition.Id,
                Currency = Currency.SAR,
                BillingCycle = BillingCycle.Lifetime,
                Amount = 3710.00m,
            },
        };

        var enterprisePrices = new List<EditionPrice>
        {
            new()
            {
                Id = Guid.NewGuid(),
                EditionId = enterpriseEdition.Id,
                Currency = Currency.USD,
                BillingCycle = BillingCycle.Monthly,
                Amount = 99.00m,
            },
            new()
            {
                Id = Guid.NewGuid(),
                EditionId = enterpriseEdition.Id,
                Currency = Currency.USD,
                BillingCycle = BillingCycle.Yearly,
                Amount = 990.00m,
            },
            new()
            {
                Id = Guid.NewGuid(),
                EditionId = enterpriseEdition.Id,
                Currency = Currency.USD,
                BillingCycle = BillingCycle.Lifetime,
                Amount = 1990.00m,
            },
            // EUR pricing
            new()
            {
                Id = Guid.NewGuid(),
                EditionId = enterpriseEdition.Id,
                Currency = Currency.EUR,
                BillingCycle = BillingCycle.Monthly,
                Amount = 89.00m,
            },
            new()
            {
                Id = Guid.NewGuid(),
                EditionId = enterpriseEdition.Id,
                Currency = Currency.EUR,
                BillingCycle = BillingCycle.Yearly,
                Amount = 890.00m,
            },
            new()
            {
                Id = Guid.NewGuid(),
                EditionId = enterpriseEdition.Id,
                Currency = Currency.EUR,
                BillingCycle = BillingCycle.Lifetime,
                Amount = 1790.00m,
            },
            // SAR pricing
            new()
            {
                Id = Guid.NewGuid(),
                EditionId = enterpriseEdition.Id,
                Currency = Currency.SAR,
                BillingCycle = BillingCycle.Monthly,
                Amount = 371.00m,
            },
            new()
            {
                Id = Guid.NewGuid(),
                EditionId = enterpriseEdition.Id,
                Currency = Currency.SAR,
                BillingCycle = BillingCycle.Yearly,
                Amount = 3710.00m,
            },
            new()
            {
                Id = Guid.NewGuid(),
                EditionId = enterpriseEdition.Id,
                Currency = Currency.SAR,
                BillingCycle = BillingCycle.Lifetime,
                Amount = 7460.00m,
            },
        };

        foreach (var price in standardPrices)
            await priceRepo.UpsertAsync(price);
        foreach (var price in enterprisePrices)
            await priceRepo.UpsertAsync(price);
        await unitOfWork.SaveChangesAsync();

        logger.LogInformation(
            "EditionSeeder: Created 3 default editions — Free ({Free}), Standard ({Standard}), Enterprise ({Enterprise}) features. "
                + "Seeded {StdPrices} Standard prices + {EntPrices} Enterprise prices (USD/EUR/SAR × Monthly/Yearly/Lifetime). Fallback: Standard→Free, Enterprise→Free",
            freeEdition.Features.Count,
            standardEdition.Features.Count,
            enterpriseEdition.Features.Count,
            standardPrices.Count,
            enterprisePrices.Count
        );
    }

    private static Edition CreateEdition(
        string name,
        string displayNameEn,
        string displayNameAr,
        string description,
        int tierLevel,
        bool allowMonthly,
        bool allowYearly,
        bool allowLifetime,
        bool allowTrial,
        List<EditionFeature> features,
        string? tagline = null,
        string? recommendationLabels = null,
        EditionCategory? category = null
    )
    {
        var editionId = Guid.NewGuid();

        foreach (var f in features)
            f.EditionId = editionId;

        return new Edition
        {
            Id = editionId,
            Name = name,
            DisplayNameEn = displayNameEn,
            DisplayNameAr = displayNameAr,
            Description = description,
            Tagline = tagline,
            RecommendationLabels = recommendationLabels,
            TierLevel = tierLevel,
            AllowMonthly = allowMonthly,
            AllowYearly = allowYearly,
            AllowLifetime = allowLifetime,
            AllowTrial = allowTrial,
            TrialDurationDays = allowTrial ? 14 : 0,
            TrialIsFree = true,
            TrialDiscountPercent = 100,
            IsSystem = true,
            IsRetired = false,
            IsSelfServiceEnabled = true,
            EditionCategoryId = category?.Id,
            Features = features,
        };
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  FREE TIER  —  Limited modules, low quotas, no advanced security
    // ═══════════════════════════════════════════════════════════════════════

    private static List<EditionFeature> GetFreeFeatureValues(Dictionary<string, Feature> features)
    {
        var values = new Dictionary<string, string>
        {
            // ── Identity: Admin Management ──
            ["Identity.Admins.Enabled"] = "true",
            ["Identity.Admins.MaxPerTenant"] = "2",
            ["Identity.Admins.Transfer.Enabled"] = "false",
            ["Identity.Admins.ResetPassword.Enabled"] = "true",
            // ── Identity: User Management ──
            ["Identity.Users.Enabled"] = "true",
            ["Identity.Users.MaxPerTenant"] = "5",
            ["Identity.Users.Unlock.Enabled"] = "false",
            // ── Identity: Role Management ──
            ["Identity.Roles.Enabled"] = "true",
            ["Identity.Roles.MaxPerTenant"] = "2",
            ["Identity.Roles.Clone.Enabled"] = "false",
            // ── Identity: User Groups ──
            ["Identity.UserGroups.Enabled"] = "false",
            ["Identity.UserGroups.MaxPerTenant"] = "0",
            ["Identity.UserGroups.Restrictions.Enabled"] = "false",
            // ── Identity: Security (all off for free) ──
            ["Identity.Impersonation.Enabled"] = "false",
            ["Identity.DrillDown.Enabled"] = "false",
            ["Identity.BulkOperations.Enabled"] = "false",
            ["Identity.CascadeDelete.Enabled"] = "false",
            ["Identity.Require2FA"] = "false",
            ["Identity.PasswordPolicy.MinLength"] = "0",
            ["Identity.Login.MaxAttempts"] = "0",
            ["Identity.Session.TimeoutMinutes"] = "0",
            ["Identity.Session.MaxConcurrent"] = "0",
            ["Identity.SecurityPage.Enabled"] = "false",
            ["Identity.2FA.Enabled"] = "false",
            ["Identity.ExternalLogin.Enabled"] = "false",
            // ── Identity: External Providers & OAuth Apps ──
            ["Identity.IdentityProviders.Enabled"] = "false",
            ["Identity.IdentityProviders.MaxPerTenant"] = "0",
            ["Identity.OAuthApps.Enabled"] = "false",
            ["Identity.OAuthApps.MaxPerTenant"] = "0",
            // ── Identity: Audit (off for free) ──
            ["Identity.Audit.Enabled"] = "false",
            ["Identity.Audit.RetentionDays"] = "0",
            ["Identity.Audit.Export.Enabled"] = "false",
            // ── Identity: RecycleBin ──
            ["Identity.RecycleBin.Enabled"] = "false",
            // ── Identity: Notifications ──
            ["Identity.Notifications.Enabled"] = "false",
            ["Identity.Notifications.MaxPerDay"] = "0",
            // ── Identity: Menu & Dashboard ──
            ["Identity.MenuCustomization.Enabled"] = "false",
            ["Identity.Dashboard.Enabled"] = "true",
            ["Identity.Dashboard.ExportReports.Enabled"] = "false",
            // ── Identity: Theme Marketplace ──
            ["Identity.ThemeMarketplace.Enabled"] = "false",
            // ── Identity: Dashboard Builder (all off for free) ──
            ["Identity.DashboardBuilder.Enabled"] = "false",
            ["Identity.DashboardBuilder.MaxLayouts"] = "0",
            ["Identity.DashboardBuilder.CustomColors.Enabled"] = "false",
            ["Identity.DashboardBuilder.Gradients.Enabled"] = "false",
            ["Identity.DashboardBuilder.ComponentStyles.Enabled"] = "false",
            ["Identity.DashboardBuilder.HoverEffects.Enabled"] = "false",
            ["Identity.DashboardBuilder.AdminOverride.Enabled"] = "false",
            ["Identity.DashboardBuilder.AdminOverride.PathControl"] = "false",
            ["Identity.DashboardBuilder.Presets.Enabled"] = "false",
            ["Identity.DashboardBuilder.Presets.MaxSaved"] = "0",
            ["Identity.DashboardBuilder.ExportImport.Enabled"] = "false",
            ["Identity.DashboardBuilder.LogoCustomization.Enabled"] = "false",

            // ── Tenancy (minimal — can only exist, no hierarchy) ──
            ["Tenancy.Enabled"] = "true",
            ["Tenancy.MaxDirectChildren"] = "0",
            ["Tenancy.MaxDepth"] = "0",
            ["Tenancy.RetailerEditions"] = "false",
            ["Tenancy.MaxRetailEditions"] = "0",
            ["Identity.AdminPoolMode"] = "per_child",
            ["Identity.TotalAdminPool"] = "0",
            ["Identity.TotalTenantPool"] = "0",
            ["Tenancy.Settings.Enabled"] = "false",
            ["Tenancy.Management.Enabled"] = "false",
            ["Tenancy.PermissionCustomize.Enabled"] = "false",
            ["Tenancy.Logo.Enabled"] = "false",
            ["Tenancy.Branding.Enabled"] = "false",
            ["Tenancy.CustomDomain.Enabled"] = "true",
            ["Tenancy.MaxCustomDomains"] = "-1",

            // ── Communication (all off) ──
            ["Communication.Enabled"] = "false",
            ["Communication.EmailTemplates.Enabled"] = "false",
            ["Communication.EmailTemplates.MaxPerTenant"] = "0",
            ["Communication.ManualEmails.Enabled"] = "false",
            ["Communication.ManualEmails.MaxPerDay"] = "0",
            ["Communication.BulkEmails.Enabled"] = "false",
            ["Communication.Notifications.Enabled"] = "false",
            ["Communication.Webhooks.Enabled"] = "false",
            ["Communication.Webhooks.MaxPerTenant"] = "0",

            // ── Media (off) ──
            ["Media.Enabled"] = "false",
            ["Media.MaxStorageMB"] = "0",
            ["Media.MaxFileSizeMB"] = "0",
            ["Media.ImageProcessing.Enabled"] = "false",
            ["Media.AllowedTypes"] = " ",

            // ── Entitlements (off) ──
            ["Entitlements.Enabled"] = "false",
            ["Entitlements.Editions.Enabled"] = "false",
            ["Entitlements.Features.Enabled"] = "false",
            ["Entitlements.Subscriptions.Enabled"] = "false",
            ["Entitlements.TenantOverrides.Enabled"] = "false",
            ["Entitlements.StripeConnect.Enabled"] = "false",
            ["Entitlements.Commissions.Enabled"] = "false",
            ["Entitlements.TenantStripeConnect.Enabled"] = "false",
            ["Entitlements.Billing.Enabled"] = "false",
            ["Entitlements.Billing.Export.Enabled"] = "false",
            ["Entitlements.Analytics.Enabled"] = "false",
            ["Entitlements.TenantGateways.Enabled"] = "false",
            // ── Entitlements: Tier 2 (off) ──
            ["Entitlements.TenantPlans.Enabled"] = "false",
            ["Entitlements.TenantPlans.MaxPerTenant"] = "0",
            ["Entitlements.UserSubscriptions.Enabled"] = "false",
            ["Entitlements.UserSubscriptions.MaxPerTenant"] = "0",

            // ── Plugins (all off for free) ──
            ["Plugins.Enabled"] = "false",
            ["Plugins.MaxInstalled"] = "0",
            ["Plugins.Tier1Access"] = "false",
            ["Plugins.MarketplaceBrowse"] = "false",
            ["Plugins.MarketplaceInstall"] = "false",
            ["Plugins.CustomDevelop"] = "false",

            // ── Marketplace (all off for free) ──
            ["Marketplace.Enabled"] = "false",
            ["Marketplace.SubmitApps"] = "false",
            ["Marketplace.Monetization"] = "false",
            ["Marketplace.MaxListings"] = "0",

            // ── Compliance (Legally required — enabled for all tiers) ──
            ["Compliance.Enabled"] = "true",
            ["Compliance.ConsentManagement.Enabled"] = "true",
            ["Compliance.Dsr.Enabled"] = "true",
            ["Compliance.Dsr.MaxActivePerTenant"] = "-1",
            ["Compliance.Dsr.SlaHours"] = "720",
            ["Compliance.Retention.Enabled"] = "true",
            ["Compliance.DataInventory.Enabled"] = "true",
            ["Compliance.Reports.Enabled"] = "true",
            ["Compliance.Reports.MaxPerMonth"] = "-1",
            ["Compliance.Regulations.MaxPerTenant"] = "-1",
            ["Compliance.AutoDsrExecution.Enabled"] = "true",
            ["Compliance.ConsentExpiry.Enabled"] = "true",

            // ── Mock Business Modules (all off for Free) ──
            ["Modules.CRM.Enabled"] = "false",
            ["Modules.CRM.Contacts.Max"] = "0",
            ["Modules.CRM.Leads.Enabled"] = "false",
            ["Modules.CRM.Pipelines.Enabled"] = "false",
            ["Modules.CRM.Reports.Enabled"] = "false",
            ["Modules.HRMS.Enabled"] = "false",
            ["Modules.HRMS.Employees.Max"] = "0",
            ["Modules.HRMS.Payroll.Enabled"] = "false",
            ["Modules.HRMS.Attendance.Enabled"] = "false",
            ["Modules.HRMS.Performance.Enabled"] = "false",
            ["Modules.Inventory.Enabled"] = "false",
            ["Modules.Inventory.Products.Max"] = "0",
            ["Modules.Inventory.Warehouses.Enabled"] = "false",
            ["Modules.Inventory.StockAlerts.Enabled"] = "false",
            ["Modules.Inventory.Reports.Enabled"] = "false",
            ["Modules.Accounting.Enabled"] = "false",
            ["Modules.Accounting.Invoices.Max"] = "0",
            ["Modules.Accounting.MultiCurrency.Enabled"] = "false",
            ["Modules.Accounting.TaxReporting.Enabled"] = "false",
            ["Modules.Accounting.Reports.Enabled"] = "false",
            ["Modules.Payroll.Enabled"] = "false",
            ["Modules.Payroll.Employees.Max"] = "0",
            ["Modules.Payroll.DirectDeposit.Enabled"] = "false",
            ["Modules.Payroll.TaxFiling.Enabled"] = "false",
            ["Modules.Payroll.Reports.Enabled"] = "false",

            // ── Marketing Features (display-only) ──
            ["Marketing.Support.Level"] = "Community",
            ["Marketing.Support.ResponseTime"] = "72h",
            ["Marketing.Support.Channels"] = "Email",
            ["Marketing.SLA.Uptime"] = "99.5%",
            ["Marketing.Onboarding.Type"] = "Self-serve",
            ["Marketing.AccountManager"] = "false",
            ["Marketing.Training.Sessions"] = "0",
            ["Marketing.DataRetention"] = "30 days",
            ["Marketing.Backup.Frequency"] = "Weekly",
            ["Marketing.SSO.Enabled"] = "false",
        };

        var labels = new Dictionary<string, (string En, string Ar)>
        {
            ["Identity.Admins.MaxPerTenant"] = ("Up to 2 Admins", "حتى 2 مسؤولين"),
            ["Identity.Users.MaxPerTenant"] = ("Up to 5 Users", "حتى 5 مستخدمين"),
            ["Identity.Roles.MaxPerTenant"] = ("Up to 2 Roles", "حتى 2 أدوار"),
            ["Marketing.Support.Level"] = ("Community Support", "دعم المجتمع"),
            ["Marketing.Support.ResponseTime"] = ("72h Response Time", "وقت استجابة 72 ساعة"),
            ["Marketing.Support.Channels"] = ("Email Only", "البريد الإلكتروني فقط"),
            ["Marketing.SLA.Uptime"] = ("99.5% Uptime SLA", "اتفاقية 99.5% وقت تشغيل"),
            ["Marketing.Onboarding.Type"] = ("Self-serve Docs", "وثائق خدمة ذاتية"),
            ["Marketing.DataRetention"] = ("30-Day Data Retention", "احتفاظ بالبيانات 30 يوماً"),
            ["Marketing.Backup.Frequency"] = ("Weekly Backups", "نسخ احتياطية أسبوعية"),
        };

        // Curated highlights for the Free plan card (what customers see first)
        var highlights = new Dictionary<string, int>
        {
            ["Identity.Admins.MaxPerTenant"] = 1,
            ["Identity.Users.MaxPerTenant"] = 2,
            ["Marketing.Support.Level"] = 3,
            ["Marketing.SLA.Uptime"] = 4,
            ["Marketing.Onboarding.Type"] = 5,
        };

        return BuildFeatures(features, values, labels, highlights);
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  STANDARD TIER  —  Most modules enabled, moderate quotas, core security
    // ═══════════════════════════════════════════════════════════════════════

    private static List<EditionFeature> GetStandardFeatureValues(
        Dictionary<string, Feature> features
    )
    {
        var values = new Dictionary<string, string>
        {
            // ── Identity: Admin Management ──
            ["Identity.Admins.Enabled"] = "true",
            ["Identity.Admins.MaxPerTenant"] = "25",
            ["Identity.Admins.Transfer.Enabled"] = "false",
            ["Identity.Admins.ResetPassword.Enabled"] = "true",
            // ── Identity: User Management ──
            ["Identity.Users.Enabled"] = "true",
            ["Identity.Users.MaxPerTenant"] = "100",
            ["Identity.Users.Unlock.Enabled"] = "true",
            // ── Identity: Role Management ──
            ["Identity.Roles.Enabled"] = "true",
            ["Identity.Roles.MaxPerTenant"] = "10",
            ["Identity.Roles.Clone.Enabled"] = "true",
            // ── Identity: User Groups ──
            ["Identity.UserGroups.Enabled"] = "true",
            ["Identity.UserGroups.MaxPerTenant"] = "10",
            ["Identity.UserGroups.Restrictions.Enabled"] = "true",
            // ── Identity: Security ──
            ["Identity.Impersonation.Enabled"] = "true",
            ["Identity.DrillDown.Enabled"] = "true",
            ["Identity.BulkOperations.Enabled"] = "true",
            ["Identity.CascadeDelete.Enabled"] = "false",
            ["Identity.Require2FA"] = "false",
            ["Identity.PasswordPolicy.MinLength"] = "8",
            ["Identity.Login.MaxAttempts"] = "5",
            ["Identity.Session.TimeoutMinutes"] = "60",
            ["Identity.Session.MaxConcurrent"] = "5",
            ["Identity.SecurityPage.Enabled"] = "true",
            ["Identity.2FA.Enabled"] = "true",
            ["Identity.ExternalLogin.Enabled"] = "true",
            // ── Identity: External Providers & OAuth Apps ──
            ["Identity.IdentityProviders.Enabled"] = "true",
            ["Identity.IdentityProviders.MaxPerTenant"] = "2",
            ["Identity.OAuthApps.Enabled"] = "true",
            ["Identity.OAuthApps.MaxPerTenant"] = "5",
            // ── Identity: Audit ──
            ["Identity.Audit.Enabled"] = "true",
            ["Identity.Audit.RetentionDays"] = "90",
            ["Identity.Audit.Export.Enabled"] = "true",
            // ── Identity: RecycleBin ──
            ["Identity.RecycleBin.Enabled"] = "true",
            // ── Identity: Notifications ──
            ["Identity.Notifications.Enabled"] = "true",
            ["Identity.Notifications.MaxPerDay"] = "500",
            // ── Identity: Menu & Dashboard ──
            ["Identity.MenuCustomization.Enabled"] = "true",
            ["Identity.Dashboard.Enabled"] = "true",
            ["Identity.Dashboard.ExportReports.Enabled"] = "true",
            // ── Identity: Theme Marketplace ──
            ["Identity.ThemeMarketplace.Enabled"] = "true",
            // ── Identity: Dashboard Builder (moderate — core features, limited presets) ──
            ["Identity.DashboardBuilder.Enabled"] = "true",
            ["Identity.DashboardBuilder.MaxLayouts"] = "8",
            ["Identity.DashboardBuilder.CustomColors.Enabled"] = "false",
            ["Identity.DashboardBuilder.Gradients.Enabled"] = "false",
            ["Identity.DashboardBuilder.ComponentStyles.Enabled"] = "true",
            ["Identity.DashboardBuilder.HoverEffects.Enabled"] = "false",
            ["Identity.DashboardBuilder.AdminOverride.Enabled"] = "true",
            ["Identity.DashboardBuilder.AdminOverride.PathControl"] = "false",
            ["Identity.DashboardBuilder.Presets.Enabled"] = "true",
            ["Identity.DashboardBuilder.Presets.MaxSaved"] = "3",
            ["Identity.DashboardBuilder.ExportImport.Enabled"] = "false",
            ["Identity.DashboardBuilder.LogoCustomization.Enabled"] = "false",

            // ── Tenancy ──
            ["Tenancy.Enabled"] = "true",
            ["Tenancy.MaxDirectChildren"] = "5",
            ["Tenancy.MaxDepth"] = "3",
            ["Tenancy.RetailerEditions"] = "false",
            ["Tenancy.MaxRetailEditions"] = "0",
            ["Identity.AdminPoolMode"] = "per_child",
            ["Identity.TotalAdminPool"] = "0",
            ["Identity.TotalTenantPool"] = "0",
            ["Tenancy.Settings.Enabled"] = "true",
            ["Tenancy.Management.Enabled"] = "true",
            ["Tenancy.PermissionCustomize.Enabled"] = "true",
            ["Tenancy.Logo.Enabled"] = "true",
            ["Tenancy.Branding.Enabled"] = "false",
            ["Tenancy.CustomDomain.Enabled"] = "true",
            ["Tenancy.MaxCustomDomains"] = "3",

            // ── Communication ──
            ["Communication.Enabled"] = "true",
            ["Communication.EmailTemplates.Enabled"] = "true",
            ["Communication.EmailTemplates.MaxPerTenant"] = "25",
            ["Communication.ManualEmails.Enabled"] = "true",
            ["Communication.ManualEmails.MaxPerDay"] = "100",
            ["Communication.BulkEmails.Enabled"] = "true",
            ["Communication.Notifications.Enabled"] = "true",
            ["Communication.Webhooks.Enabled"] = "true",
            ["Communication.Webhooks.MaxPerTenant"] = "10",

            // ── Media ──
            ["Media.Enabled"] = "true",
            ["Media.MaxStorageMB"] = "5120",
            ["Media.MaxFileSizeMB"] = "50",
            ["Media.ImageProcessing.Enabled"] = "true",
            ["Media.AllowedTypes"] = "image/*,application/pdf,text/*",

            // ── Entitlements ──
            ["Entitlements.Enabled"] = "false",
            ["Entitlements.Editions.Enabled"] = "false",
            ["Entitlements.Features.Enabled"] = "false",
            ["Entitlements.Subscriptions.Enabled"] = "false",
            ["Entitlements.TenantOverrides.Enabled"] = "false",
            ["Entitlements.StripeConnect.Enabled"] = "true",
            ["Entitlements.Commissions.Enabled"] = "true",
            ["Entitlements.TenantStripeConnect.Enabled"] = "true",
            ["Entitlements.Billing.Enabled"] = "true",
            ["Entitlements.Billing.Export.Enabled"] = "false",
            ["Entitlements.Analytics.Enabled"] = "true",
            ["Entitlements.TenantGateways.Enabled"] = "true",
            // ── Entitlements: Tier 2 (enabled with limits) ──
            ["Entitlements.TenantPlans.Enabled"] = "true",
            ["Entitlements.TenantPlans.MaxPerTenant"] = "5",
            ["Entitlements.UserSubscriptions.Enabled"] = "true",
            ["Entitlements.UserSubscriptions.MaxPerTenant"] = "100",

            // ── Plugins (browse + install enabled; custom develop locked to Enterprise) ──
            ["Plugins.Enabled"] = "true",
            ["Plugins.MaxInstalled"] = "5",
            ["Plugins.Tier1Access"] = "true",
            ["Plugins.MarketplaceBrowse"] = "true",
            ["Plugins.MarketplaceInstall"] = "true",
            ["Plugins.CustomDevelop"] = "false",

            // ── Marketplace (off for Standard — vendors must be Enterprise) ──
            ["Marketplace.Enabled"] = "false",
            ["Marketplace.SubmitApps"] = "false",
            ["Marketplace.Monetization"] = "false",
            ["Marketplace.MaxListings"] = "0",

            // ── Compliance (Legally required — enabled for all tiers) ──
            ["Compliance.Enabled"] = "true",
            ["Compliance.ConsentManagement.Enabled"] = "true",
            ["Compliance.Dsr.Enabled"] = "true",
            ["Compliance.Dsr.MaxActivePerTenant"] = "-1",
            ["Compliance.Dsr.SlaHours"] = "168",  // 7-day SLA for Standard
            ["Compliance.Retention.Enabled"] = "true",
            ["Compliance.DataInventory.Enabled"] = "true",
            ["Compliance.Reports.Enabled"] = "true",
            ["Compliance.Reports.MaxPerMonth"] = "-1",
            ["Compliance.Regulations.MaxPerTenant"] = "-1",
            ["Compliance.AutoDsrExecution.Enabled"] = "true",
            ["Compliance.ConsentExpiry.Enabled"] = "true",

            // ── Mock Business Modules (CRM + HRMS enabled for Standard) ──
            ["Modules.CRM.Enabled"] = "true",
            ["Modules.CRM.Contacts.Max"] = "1000",
            ["Modules.CRM.Leads.Enabled"] = "true",
            ["Modules.CRM.Pipelines.Enabled"] = "true",
            ["Modules.CRM.Reports.Enabled"] = "false",
            ["Modules.HRMS.Enabled"] = "true",
            ["Modules.HRMS.Employees.Max"] = "100",
            ["Modules.HRMS.Payroll.Enabled"] = "false",
            ["Modules.HRMS.Attendance.Enabled"] = "true",
            ["Modules.HRMS.Performance.Enabled"] = "false",
            ["Modules.Inventory.Enabled"] = "false",
            ["Modules.Inventory.Products.Max"] = "0",
            ["Modules.Inventory.Warehouses.Enabled"] = "false",
            ["Modules.Inventory.StockAlerts.Enabled"] = "false",
            ["Modules.Inventory.Reports.Enabled"] = "false",
            ["Modules.Accounting.Enabled"] = "false",
            ["Modules.Accounting.Invoices.Max"] = "0",
            ["Modules.Accounting.MultiCurrency.Enabled"] = "false",
            ["Modules.Accounting.TaxReporting.Enabled"] = "false",
            ["Modules.Accounting.Reports.Enabled"] = "false",
            ["Modules.Payroll.Enabled"] = "false",
            ["Modules.Payroll.Employees.Max"] = "0",
            ["Modules.Payroll.DirectDeposit.Enabled"] = "false",
            ["Modules.Payroll.TaxFiling.Enabled"] = "false",
            ["Modules.Payroll.Reports.Enabled"] = "false",

            // ── Marketing Features (display-only) ──
            ["Marketing.Support.Level"] = "Business",
            ["Marketing.Support.ResponseTime"] = "24h",
            ["Marketing.Support.Channels"] = "Email, Chat",
            ["Marketing.SLA.Uptime"] = "99.9%",
            ["Marketing.Onboarding.Type"] = "Guided",
            ["Marketing.AccountManager"] = "false",
            ["Marketing.Training.Sessions"] = "2",
            ["Marketing.DataRetention"] = "1 year",
            ["Marketing.Backup.Frequency"] = "Daily",
            ["Marketing.SSO.Enabled"] = "false",
        };

        var labels = new Dictionary<string, (string En, string Ar)>
        {
            ["Identity.Admins.MaxPerTenant"] = ("Up to 25 Admins", "حتى 25 مسؤولاً"),
            ["Identity.Users.MaxPerTenant"] = ("Up to 100 Users", "حتى 100 مستخدم"),
            ["Identity.Roles.MaxPerTenant"] = ("Up to 10 Roles", "حتى 10 أدوار"),
            ["Modules.CRM.Contacts.Max"] = ("Up to 1,000 Contacts", "حتى 1,000 جهة اتصال"),
            ["Modules.HRMS.Employees.Max"] = ("Up to 100 Employees", "حتى 100 موظف"),
            ["Marketing.Support.Level"] = ("Business Support", "دعم الأعمال"),
            ["Marketing.Support.ResponseTime"] = ("24h Response Time", "وقت استجابة 24 ساعة"),
            ["Marketing.Support.Channels"] = ("Email & Live Chat", "البريد الإلكتروني والدردشة"),
            ["Marketing.SLA.Uptime"] = ("99.9% Uptime SLA", "اتفاقية 99.9% وقت تشغيل"),
            ["Marketing.Onboarding.Type"] = ("Guided Onboarding", "تأهيل مُوجَّه"),
            ["Marketing.Training.Sessions"] = ("2 Training Sessions", "جلستا تدريب"),
            ["Marketing.DataRetention"] = ("1-Year Data Retention", "احتفاظ بالبيانات لمدة سنة"),
            ["Marketing.Backup.Frequency"] = ("Daily Backups", "نسخ احتياطية يومية"),
        };

        // Curated highlights for the Standard plan card
        var highlights = new Dictionary<string, int>
        {
            ["Identity.Admins.MaxPerTenant"] = 1,
            ["Identity.Users.MaxPerTenant"] = 2,
            ["Modules.CRM.Contacts.Max"] = 3,
            ["Modules.HRMS.Employees.Max"] = 4,
            ["Marketing.Support.Level"] = 5,
            ["Marketing.SLA.Uptime"] = 6,
            ["Marketing.Backup.Frequency"] = 7,
        };

        return BuildFeatures(features, values, labels, highlights);
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  ENTERPRISE TIER  —  Everything enabled, unlimited quotas, all security
    // ═══════════════════════════════════════════════════════════════════════

    private static List<EditionFeature> GetEnterpriseFeatureValues(
        Dictionary<string, Feature> features
    )
    {
        var values = new Dictionary<string, string>
        {
            // ── Identity: Admin Management ──
            ["Identity.Admins.Enabled"] = "true",
            ["Identity.Admins.MaxPerTenant"] = "-1",
            ["Identity.Admins.Transfer.Enabled"] = "true",
            ["Identity.Admins.ResetPassword.Enabled"] = "true",
            // ── Identity: User Management ──
            ["Identity.Users.Enabled"] = "true",
            ["Identity.Users.MaxPerTenant"] = "-1",
            ["Identity.Users.Unlock.Enabled"] = "true",
            // ── Identity: Role Management ──
            ["Identity.Roles.Enabled"] = "true",
            ["Identity.Roles.MaxPerTenant"] = "-1",
            ["Identity.Roles.Clone.Enabled"] = "true",
            // ── Identity: User Groups ──
            ["Identity.UserGroups.Enabled"] = "true",
            ["Identity.UserGroups.MaxPerTenant"] = "-1",
            ["Identity.UserGroups.Restrictions.Enabled"] = "true",
            // ── Identity: Security ──
            ["Identity.Impersonation.Enabled"] = "true",
            ["Identity.DrillDown.Enabled"] = "true",
            ["Identity.BulkOperations.Enabled"] = "true",
            ["Identity.CascadeDelete.Enabled"] = "true",
            ["Identity.Require2FA"] = "true",
            ["Identity.PasswordPolicy.MinLength"] = "12",
            ["Identity.Login.MaxAttempts"] = "3",
            ["Identity.Session.TimeoutMinutes"] = "120",
            ["Identity.Session.MaxConcurrent"] = "-1",
            ["Identity.SecurityPage.Enabled"] = "true",
            ["Identity.2FA.Enabled"] = "true",
            ["Identity.ExternalLogin.Enabled"] = "true",
            // ── Identity: External Providers & OAuth Apps ──
            ["Identity.IdentityProviders.Enabled"] = "true",
            ["Identity.IdentityProviders.MaxPerTenant"] = "-1",
            ["Identity.OAuthApps.Enabled"] = "true",
            ["Identity.OAuthApps.MaxPerTenant"] = "-1",
            // ── Identity: Audit ──
            ["Identity.Audit.Enabled"] = "true",
            ["Identity.Audit.RetentionDays"] = "365",
            ["Identity.Audit.Export.Enabled"] = "true",
            // ── Identity: RecycleBin ──
            ["Identity.RecycleBin.Enabled"] = "true",
            // ── Identity: Notifications ──
            ["Identity.Notifications.Enabled"] = "true",
            ["Identity.Notifications.MaxPerDay"] = "-1",
            // ── Identity: Menu & Dashboard ──
            ["Identity.MenuCustomization.Enabled"] = "true",
            ["Identity.Dashboard.Enabled"] = "true",
            ["Identity.Dashboard.ExportReports.Enabled"] = "true",
            // ── Identity: Theme Marketplace ──
            ["Identity.ThemeMarketplace.Enabled"] = "true",
            // ── Identity: Dashboard Builder (full — everything enabled, unlimited) ──
            ["Identity.DashboardBuilder.Enabled"] = "true",
            ["Identity.DashboardBuilder.MaxLayouts"] = "-1",
            ["Identity.DashboardBuilder.CustomColors.Enabled"] = "true",
            ["Identity.DashboardBuilder.Gradients.Enabled"] = "true",
            ["Identity.DashboardBuilder.ComponentStyles.Enabled"] = "true",
            ["Identity.DashboardBuilder.HoverEffects.Enabled"] = "true",
            ["Identity.DashboardBuilder.AdminOverride.Enabled"] = "true",
            ["Identity.DashboardBuilder.AdminOverride.PathControl"] = "true",
            ["Identity.DashboardBuilder.Presets.Enabled"] = "true",
            ["Identity.DashboardBuilder.Presets.MaxSaved"] = "-1",
            ["Identity.DashboardBuilder.ExportImport.Enabled"] = "true",
            ["Identity.DashboardBuilder.LogoCustomization.Enabled"] = "true",

            // ── Tenancy ──
            ["Tenancy.Enabled"] = "true",
            ["Tenancy.MaxDirectChildren"] = "-1",
            ["Tenancy.MaxDepth"] = "10",
            ["Tenancy.RetailerEditions"] = "true",
            ["Tenancy.MaxRetailEditions"] = "10",
            ["Identity.AdminPoolMode"] = "shared",
            ["Identity.TotalAdminPool"] = "20000",
            ["Identity.TotalTenantPool"] = "1000",
            ["Tenancy.Settings.Enabled"] = "true",
            ["Tenancy.Management.Enabled"] = "true",
            ["Tenancy.PermissionCustomize.Enabled"] = "true",
            ["Tenancy.Logo.Enabled"] = "true",
            ["Tenancy.Branding.Enabled"] = "true",
            ["Tenancy.CustomDomain.Enabled"] = "true",
            ["Tenancy.MaxCustomDomains"] = "-1",

            // ── Communication ──
            ["Communication.Enabled"] = "true",
            ["Communication.EmailTemplates.Enabled"] = "true",
            ["Communication.EmailTemplates.MaxPerTenant"] = "-1",
            ["Communication.ManualEmails.Enabled"] = "true",
            ["Communication.ManualEmails.MaxPerDay"] = "-1",
            ["Communication.BulkEmails.Enabled"] = "true",
            ["Communication.Notifications.Enabled"] = "true",
            ["Communication.Webhooks.Enabled"] = "true",
            ["Communication.Webhooks.MaxPerTenant"] = "-1",

            // ── Media ──
            ["Media.Enabled"] = "true",
            ["Media.MaxStorageMB"] = "-1",
            ["Media.MaxFileSizeMB"] = "500",
            ["Media.ImageProcessing.Enabled"] = "true",
            ["Media.AllowedTypes"] = "*/*",

            // ── Entitlements ──
            ["Entitlements.Enabled"] = "true",
            ["Entitlements.Editions.Enabled"] = "true",
            ["Entitlements.Features.Enabled"] = "true",
            ["Entitlements.Subscriptions.Enabled"] = "true",
            ["Entitlements.TenantOverrides.Enabled"] = "true",
            ["Entitlements.StripeConnect.Enabled"] = "true",
            ["Entitlements.Commissions.Enabled"] = "true",
            ["Entitlements.TenantStripeConnect.Enabled"] = "true",
            ["Entitlements.Billing.Enabled"] = "true",
            ["Entitlements.Billing.Export.Enabled"] = "true",
            ["Entitlements.Analytics.Enabled"] = "true",
            ["Entitlements.TenantGateways.Enabled"] = "true",
            // ── Entitlements: Tier 2 (unlimited) ──
            ["Entitlements.TenantPlans.Enabled"] = "true",
            ["Entitlements.TenantPlans.MaxPerTenant"] = "-1",
            ["Entitlements.UserSubscriptions.Enabled"] = "true",
            ["Entitlements.UserSubscriptions.MaxPerTenant"] = "-1",

            // ── Plugins (everything enabled, unlimited installs) ──
            ["Plugins.Enabled"] = "true",
            ["Plugins.MaxInstalled"] = "-1",
            ["Plugins.Tier1Access"] = "true",
            ["Plugins.MarketplaceBrowse"] = "true",
            ["Plugins.MarketplaceInstall"] = "true",
            ["Plugins.CustomDevelop"] = "true",

            // ── Marketplace (fully unlocked — Enterprise can be vendors) ──
            ["Marketplace.Enabled"] = "true",
            ["Marketplace.SubmitApps"] = "true",
            ["Marketplace.Monetization"] = "true",
            ["Marketplace.MaxListings"] = "-1",

            // ── Compliance (Legally required — enabled for all tiers) ──
            ["Compliance.Enabled"] = "true",
            ["Compliance.ConsentManagement.Enabled"] = "true",
            ["Compliance.Dsr.Enabled"] = "true",
            ["Compliance.Dsr.MaxActivePerTenant"] = "-1",
            ["Compliance.Dsr.SlaHours"] = "72",  // 3-day SLA for Enterprise
            ["Compliance.Retention.Enabled"] = "true",
            ["Compliance.DataInventory.Enabled"] = "true",
            ["Compliance.Reports.Enabled"] = "true",
            ["Compliance.Reports.MaxPerMonth"] = "-1",
            ["Compliance.Regulations.MaxPerTenant"] = "-1",
            ["Compliance.AutoDsrExecution.Enabled"] = "true",
            ["Compliance.ConsentExpiry.Enabled"] = "true",

            // ── Mock Business Modules (all 5 fully enabled for Enterprise) ──
            ["Modules.CRM.Enabled"] = "true",
            ["Modules.CRM.Contacts.Max"] = "-1",
            ["Modules.CRM.Leads.Enabled"] = "true",
            ["Modules.CRM.Pipelines.Enabled"] = "true",
            ["Modules.CRM.Reports.Enabled"] = "true",
            ["Modules.HRMS.Enabled"] = "true",
            ["Modules.HRMS.Employees.Max"] = "-1",
            ["Modules.HRMS.Payroll.Enabled"] = "true",
            ["Modules.HRMS.Attendance.Enabled"] = "true",
            ["Modules.HRMS.Performance.Enabled"] = "true",
            ["Modules.Inventory.Enabled"] = "true",
            ["Modules.Inventory.Products.Max"] = "-1",
            ["Modules.Inventory.Warehouses.Enabled"] = "true",
            ["Modules.Inventory.StockAlerts.Enabled"] = "true",
            ["Modules.Inventory.Reports.Enabled"] = "true",
            ["Modules.Accounting.Enabled"] = "true",
            ["Modules.Accounting.Invoices.Max"] = "-1",
            ["Modules.Accounting.MultiCurrency.Enabled"] = "true",
            ["Modules.Accounting.TaxReporting.Enabled"] = "true",
            ["Modules.Accounting.Reports.Enabled"] = "true",
            ["Modules.Payroll.Enabled"] = "true",
            ["Modules.Payroll.Employees.Max"] = "-1",
            ["Modules.Payroll.DirectDeposit.Enabled"] = "true",
            ["Modules.Payroll.TaxFiling.Enabled"] = "true",
            ["Modules.Payroll.Reports.Enabled"] = "true",

            // ── Marketing Features (display-only) ──
            ["Marketing.Support.Level"] = "Premium",
            ["Marketing.Support.ResponseTime"] = "1h",
            ["Marketing.Support.Channels"] = "Email, Chat, Phone, Video",
            ["Marketing.SLA.Uptime"] = "99.99%",
            ["Marketing.Onboarding.Type"] = "White-glove",
            ["Marketing.AccountManager"] = "true",
            ["Marketing.Training.Sessions"] = "Unlimited",
            ["Marketing.DataRetention"] = "Unlimited",
            ["Marketing.Backup.Frequency"] = "Real-time",
            ["Marketing.SSO.Enabled"] = "true",
        };

        var labels = new Dictionary<string, (string En, string Ar)>
        {
            ["Identity.Admins.MaxPerTenant"] = ("Unlimited Admins", "مسؤولون بلا حدود"),
            ["Identity.Users.MaxPerTenant"] = ("Unlimited Users", "مستخدمون بلا حدود"),
            ["Identity.Roles.MaxPerTenant"] = ("Unlimited Roles", "أدوار بلا حدود"),
            ["Modules.CRM.Contacts.Max"] = ("Unlimited Contacts", "جهات اتصال بلا حدود"),
            ["Modules.HRMS.Employees.Max"] = ("Unlimited Employees", "موظفون بلا حدود"),
            ["Modules.Inventory.Products.Max"] = ("Unlimited Products", "منتجات بلا حدود"),
            ["Modules.Accounting.Invoices.Max"] = ("Unlimited Invoices", "فواتير بلا حدود"),
            ["Modules.Payroll.Employees.Max"] = ("Unlimited Payroll", "رواتب بلا حدود"),
            ["Marketing.Support.Level"] = ("24/7 Premium Support", "دعم متميز على مدار الساعة"),
            ["Marketing.Support.ResponseTime"] = ("1h Response Time", "وقت استجابة ساعة واحدة"),
            ["Marketing.Support.Channels"] = ("Email, Chat, Phone & Video", "البريد والدردشة والهاتف والفيديو"),
            ["Marketing.SLA.Uptime"] = ("99.99% Uptime SLA", "اتفاقية 99.99% وقت تشغيل"),
            ["Marketing.Onboarding.Type"] = ("White-glove Onboarding", "تأهيل متميز مخصص"),
            ["Marketing.AccountManager"] = ("Dedicated Account Manager", "مدير حساب مخصص"),
            ["Marketing.Training.Sessions"] = ("Unlimited Training", "تدريب بلا حدود"),
            ["Marketing.DataRetention"] = ("Unlimited Data Retention", "احتفاظ بالبيانات بلا حدود"),
            ["Marketing.Backup.Frequency"] = ("Real-time Backups", "نسخ احتياطية فورية"),
            ["Marketing.SSO.Enabled"] = ("SSO & SAML Integration", "تكامل SSO وSAML"),
        };

        // Curated highlights for the Enterprise plan card
        var highlights = new Dictionary<string, int>
        {
            ["Identity.Admins.MaxPerTenant"] = 1,
            ["Identity.Users.MaxPerTenant"] = 2,
            ["Marketing.SSO.Enabled"] = 3,
            ["Marketing.Support.Level"] = 4,
            ["Marketing.SLA.Uptime"] = 5,
            ["Marketing.AccountManager"] = 6,
            ["Marketing.Backup.Frequency"] = 7,
        };

        return BuildFeatures(features, values, labels, highlights);
    }

    /// <summary>
    /// Build EditionFeature records for ALL features in the catalog.
    /// Features explicitly listed in <paramref name="overrides"/> get the specified value.
    /// All other features get the "disabled" default (false / 0 / "").
    /// Features listed in <paramref name="highlights"/> are marked as IsHighlight=true
    /// with the specified HighlightOrder for plan card display.
    /// </summary>
    private static List<EditionFeature> BuildFeatures(
        Dictionary<string, Feature> features,
        Dictionary<string, string> overrides,
        Dictionary<string, (string En, string Ar)>? displayLabels = null,
        Dictionary<string, int>? highlights = null
    )
    {
        var result = new List<EditionFeature>();

        foreach (var (name, feature) in features)
        {
            // Use the explicit override if provided, otherwise disabled default
            var value = overrides.TryGetValue(name, out var overrideValue)
                ? overrideValue
                : GetDisabledDefault(feature.ValueType);

            var ef = new EditionFeature
            {
                Id = Guid.NewGuid(),
                FeatureId = feature.Id,
                Value = value,
                IsActive = true,
            };

            // Apply display label override if provided
            if (displayLabels != null && displayLabels.TryGetValue(name, out var label))
            {
                ef.DisplayLabelEn = label.En;
                ef.DisplayLabelAr = label.Ar;
            }

            // Apply highlight flag and order if provided
            if (highlights != null && highlights.TryGetValue(name, out var order))
            {
                ef.IsHighlight = true;
                ef.HighlightOrder = order;
            }

            result.Add(ef);
        }

        return result;
    }

    /// <summary>
    /// Returns the "disabled" default for each value type:
    /// Boolean → "false", Numeric → "0", String → ""
    /// </summary>
    private static string GetDisabledDefault(FeatureValueType type) =>
        type switch
        {
            FeatureValueType.Boolean => "false",
            FeatureValueType.Numeric => "0",
            _ => "",
        };
}
