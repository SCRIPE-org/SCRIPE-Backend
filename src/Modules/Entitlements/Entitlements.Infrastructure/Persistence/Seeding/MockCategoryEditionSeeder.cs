
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Core.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Persistence.Seeding;

/// <summary>
/// Seeds mock ERP and Healthcare category editions for testing the multi-category
/// plan picker, feature comparison, and category-tabbed UI flows.
///
/// ┌──────────────────────────────────────────────────────────────────────┐
/// │  CATEGORY EDITIONS — domain-specific plans                          │
/// │  ERP Starter      → Basic ERP modules (CRM, Inventory)             │
/// │  ERP Professional → Full ERP suite (+ Accounting, Payroll)          │
/// │  ERP Ultimate     → Unlimited ERP with premium support              │
/// │  Healthcare Basic → Core patient/clinic management                  │
/// │  Healthcare Pro   → Full clinical suite with compliance             │
/// │  Healthcare Enterprise → Unlimited with HIPAA, HL7, analytics       │
/// └──────────────────────────────────────────────────────────────────────┘
///
/// This seeder is called AFTER EditionSeeder — it relies on features already existing.
/// It creates editions in non-General categories to test the category tabs UI.
/// </summary>
public static class MockCategoryEditionSeeder
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var editionRepo = scope.ServiceProvider.GetRequiredService<IEditionRepository>();
        var featureRepo = scope.ServiceProvider.GetRequiredService<IFeatureRepository>();
        var priceRepo = scope.ServiceProvider.GetRequiredService<IEditionPriceRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IEntitlementsUnitOfWork>();
        var loggerFactory = scope.ServiceProvider.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger("MockCategoryEditionSeeder");

        // Check if category editions already exist (look for "ERP" category)
        var (existing, count) = await editionRepo.GetPagedAsync(1, 1, "ERP Starter", true);
        if (count > 0)
        {
            logger.LogInformation("MockCategoryEditionSeeder: Category editions already exist, skipping");
            return;
        }

        // Fetch seeded categories
        var categoryRepo = scope.ServiceProvider.GetRequiredService<IEditionCategoryRepository>();
        var erpCategory = await categoryRepo.GetByNameAsync("erp");
        var healthcareCategory = await categoryRepo.GetByNameAsync("healthcare");

        // Load all features for reference
        var allFeatures = await featureRepo.GetAllAsync();
        var featureByName = allFeatures.Where(f => !f.IsDeleted).ToDictionary(f => f.Name, f => f);

        // ═══════════════════════════════════════════════════════════════
        //  ERP CATEGORY EDITIONS
        // ═══════════════════════════════════════════════════════════════

        var erpStarter = CreateEdition(
            "ERP Starter", "ERP Starter", "ERP مبتدئ",
            "Basic ERP plan with CRM and Inventory modules. Perfect for small businesses.",
            tierLevel: 0, category: erpCategory,
            tagline: "Start your business journey",
            recommendationLabels: "[\"Best for Small Business\"]",
            allowMonthly: true, allowYearly: true, allowLifetime: false, allowTrial: true,
            features: BuildFeatures(featureByName, GetErpStarterValues(), GetErpStarterLabels(), GetErpStarterHighlights())
        );

        var erpPro = CreateEdition(
            "ERP Professional", "ERP Professional", "ERP احترافي",
            "Full ERP suite including CRM, HRMS, Inventory, Accounting, and Payroll modules.",
            tierLevel: 1, category: erpCategory,
            tagline: "Scale your operations",
            recommendationLabels: "[\"Most Popular\"]",
            allowMonthly: true, allowYearly: true, allowLifetime: false, allowTrial: true,
            features: BuildFeatures(featureByName, GetErpProValues(), GetErpProLabels(), GetErpProHighlights())
        );

        var erpUltimate = CreateEdition(
            "ERP Ultimate", "ERP Ultimate", "ERP النهائي",
            "Unlimited ERP with all modules, premium support, and dedicated account manager.",
            tierLevel: 2, category: erpCategory,
            tagline: "Unlimited power for enterprises",
            recommendationLabels: "[\"Best Value\"]",
            allowMonthly: true, allowYearly: true, allowLifetime: true, allowTrial: true,
            features: BuildFeatures(featureByName, GetErpUltimateValues(), GetErpUltimateLabels(), GetErpUltimateHighlights())
        );

        // ═══════════════════════════════════════════════════════════════
        //  HEALTHCARE CATEGORY EDITIONS
        // ═══════════════════════════════════════════════════════════════

        var healthBasic = CreateEdition(
            "Healthcare Basic", "Healthcare Basic", "الرعاية الصحية الأساسي",
            "Core healthcare plan for clinics and small practices.",
            tierLevel: 0, category: healthcareCategory,
            tagline: "Essential clinical tools",
            recommendationLabels: "[\"Best for Clinics\"]",
            allowMonthly: true, allowYearly: true, allowLifetime: false, allowTrial: true,
            features: BuildFeatures(featureByName, GetHealthBasicValues(), GetHealthBasicLabels(), GetHealthBasicHighlights())
        );

        var healthPro = CreateEdition(
            "Healthcare Pro", "Healthcare Pro", "الرعاية الصحية الاحترافي",
            "Full clinical suite with compliance modules and advanced reporting.",
            tierLevel: 1, category: healthcareCategory,
            tagline: "Complete clinical management",
            recommendationLabels: "[\"Most Popular\"]",
            allowMonthly: true, allowYearly: true, allowLifetime: false, allowTrial: true,
            features: BuildFeatures(featureByName, GetHealthProValues(), GetHealthProLabels(), GetHealthProHighlights())
        );

        var healthEnterprise = CreateEdition(
            "Healthcare Enterprise", "Healthcare Enterprise", "الرعاية الصحية المؤسسي",
            "Enterprise healthcare with HIPAA compliance, HL7 integration, and unlimited everything.",
            tierLevel: 2, category: healthcareCategory,
            tagline: "Enterprise-grade healthcare IT",
            recommendationLabels: "[\"Best for Hospitals\"]",
            allowMonthly: true, allowYearly: true, allowLifetime: true, allowTrial: true,
            features: BuildFeatures(featureByName, GetHealthEnterpriseValues(), GetHealthEnterpriseLabels(), GetHealthEnterpriseHighlights())
        );

        // Persist editions
        await editionRepo.AddAsync(erpStarter);
        await editionRepo.AddAsync(erpPro);
        await editionRepo.AddAsync(erpUltimate);
        await editionRepo.AddAsync(healthBasic);
        await editionRepo.AddAsync(healthPro);
        await editionRepo.AddAsync(healthEnterprise);
        await unitOfWork.SaveChangesAsync();

        // Set fallbacks
        erpPro.FallbackEditionId = erpStarter.Id;
        erpUltimate.FallbackEditionId = erpPro.Id;
        healthPro.FallbackEditionId = healthBasic.Id;
        healthEnterprise.FallbackEditionId = healthPro.Id;
        await unitOfWork.SaveChangesAsync();

        // ── Seed prices ──
        await SeedPricesAsync(priceRepo, unitOfWork,
            erpStarter.Id, 29m, 24m, 109m);
        await SeedPricesAsync(priceRepo, unitOfWork,
            erpPro.Id, 79m, 65m, 296m);
        await SeedPricesAsync(priceRepo, unitOfWork,
            erpUltimate.Id, 149m, 129m, 559m);
        await SeedPricesAsync(priceRepo, unitOfWork,
            healthBasic.Id, 39m, 33m, 146m);
        await SeedPricesAsync(priceRepo, unitOfWork,
            healthPro.Id, 89m, 75m, 334m);
        await SeedPricesAsync(priceRepo, unitOfWork,
            healthEnterprise.Id, 199m, 169m, 746m);

        logger.LogInformation(
            "MockCategoryEditionSeeder: Created 6 category editions — " +
            "ERP (Starter/Professional/Ultimate) + Healthcare (Basic/Pro/Enterprise)");
    }

    // ── Helpers ──────────────────────────────────────────────────────

    private static Edition CreateEdition(
        string name, string displayNameEn, string displayNameAr,
        string description, int tierLevel, EditionCategory? category,
        string? tagline, string? recommendationLabels,
        bool allowMonthly, bool allowYearly, bool allowLifetime, bool allowTrial,
        List<EditionFeature> features)
    {
        var editionId = Guid.NewGuid();
        foreach (var f in features) f.EditionId = editionId;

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
            EditionCategoryId = category?.Id,
            AllowMonthly = allowMonthly,
            AllowYearly = allowYearly,
            AllowLifetime = allowLifetime,
            AllowTrial = allowTrial,
            TrialDurationDays = allowTrial ? 14 : 0,
            TrialIsFree = true,
            TrialDiscountPercent = 100,
            IsSystem = false, // mock editions are not system editions
            IsRetired = false,
            IsSelfServiceEnabled = true,
            Features = features,
        };
    }

    private static async Task SeedPricesAsync(
        IEditionPriceRepository priceRepo, IEntitlementsUnitOfWork unitOfWork,
        Guid editionId, decimal monthlyUsd, decimal monthlyEur, decimal monthlySar)
    {
        var prices = new List<EditionPrice>
        {
            new() { Id = Guid.NewGuid(), EditionId = editionId, Currency = Currency.USD, BillingCycle = BillingCycle.Monthly, Amount = monthlyUsd },
            new() { Id = Guid.NewGuid(), EditionId = editionId, Currency = Currency.USD, BillingCycle = BillingCycle.Yearly, Amount = monthlyUsd * 10 },
            new() { Id = Guid.NewGuid(), EditionId = editionId, Currency = Currency.EUR, BillingCycle = BillingCycle.Monthly, Amount = monthlyEur },
            new() { Id = Guid.NewGuid(), EditionId = editionId, Currency = Currency.EUR, BillingCycle = BillingCycle.Yearly, Amount = monthlyEur * 10 },
            new() { Id = Guid.NewGuid(), EditionId = editionId, Currency = Currency.SAR, BillingCycle = BillingCycle.Monthly, Amount = monthlySar },
            new() { Id = Guid.NewGuid(), EditionId = editionId, Currency = Currency.SAR, BillingCycle = BillingCycle.Yearly, Amount = monthlySar * 10 },
        };

        foreach (var p in prices) await priceRepo.UpsertAsync(p);
        await unitOfWork.SaveChangesAsync();
    }

    private static List<EditionFeature> BuildFeatures(
        Dictionary<string, Feature> features,
        Dictionary<string, string> overrides,
        Dictionary<string, (string En, string Ar)>? displayLabels = null,
        Dictionary<string, int>? highlights = null)
    {
        var result = new List<EditionFeature>();
        foreach (var (name, feature) in features)
        {
            var value = overrides.TryGetValue(name, out var v) ? v
                : feature.ValueType switch
                {
                    FeatureValueType.Boolean => "false",
                    FeatureValueType.Numeric => "0",
                    _ => "",
                };

            var ef = new EditionFeature
            {
                Id = Guid.NewGuid(),
                FeatureId = feature.Id,
                Value = value,
                IsActive = true,
            };

            if (displayLabels != null && displayLabels.TryGetValue(name, out var label))
            {
                ef.DisplayLabelEn = label.En;
                ef.DisplayLabelAr = label.Ar;
            }

            if (highlights != null && highlights.TryGetValue(name, out var order))
            {
                ef.IsHighlight = true;
                ef.HighlightOrder = order;
            }

            result.Add(ef);
        }
        return result;
    }

    // ═══════════════════════════════════════════════════════════════
    //  ERP STARTER — CRM + Inventory basic
    // ═══════════════════════════════════════════════════════════════

    private static Dictionary<string, string> GetErpStarterValues() => new()
    {
        ["Identity.Admins.Enabled"] = "true",
        ["Identity.Admins.MaxPerTenant"] = "3",
        ["Identity.Users.Enabled"] = "true",
        ["Identity.Users.MaxPerTenant"] = "10",
        ["Identity.Roles.Enabled"] = "true",
        ["Identity.Roles.MaxPerTenant"] = "3",
        ["Modules.CRM.Enabled"] = "true",
        ["Modules.CRM.Contacts.Max"] = "500",
        ["Modules.CRM.Leads.Enabled"] = "true",
        ["Modules.Inventory.Enabled"] = "true",
        ["Modules.Inventory.Products.Max"] = "200",
        ["Marketing.Support.Level"] = "Email",
        ["Marketing.Support.ResponseTime"] = "48h",
        ["Marketing.SLA.Uptime"] = "99.5%",
    };

    private static Dictionary<string, (string En, string Ar)> GetErpStarterLabels() => new()
    {
        ["Identity.Admins.MaxPerTenant"] = ("Up to 3 Admins", "حتى 3 مسؤولين"),
        ["Identity.Users.MaxPerTenant"] = ("Up to 10 Users", "حتى 10 مستخدمين"),
        ["Modules.CRM.Contacts.Max"] = ("Up to 500 Contacts", "حتى 500 جهة اتصال"),
        ["Modules.Inventory.Products.Max"] = ("Up to 200 Products", "حتى 200 منتج"),
        ["Marketing.Support.Level"] = ("Email Support", "دعم بالبريد الإلكتروني"),
        ["Marketing.Support.ResponseTime"] = ("48h Response", "استجابة خلال 48 ساعة"),
    };

    // ═══════════════════════════════════════════════════════════════
    //  ERP PROFESSIONAL — Full ERP suite
    // ═══════════════════════════════════════════════════════════════

    private static Dictionary<string, string> GetErpProValues() => new()
    {
        ["Identity.Admins.Enabled"] = "true",
        ["Identity.Admins.MaxPerTenant"] = "15",
        ["Identity.Users.Enabled"] = "true",
        ["Identity.Users.MaxPerTenant"] = "50",
        ["Identity.Roles.Enabled"] = "true",
        ["Identity.Roles.MaxPerTenant"] = "10",
        ["Modules.CRM.Enabled"] = "true",
        ["Modules.CRM.Contacts.Max"] = "5000",
        ["Modules.CRM.Leads.Enabled"] = "true",
        ["Modules.CRM.Pipelines.Enabled"] = "true",
        ["Modules.CRM.Reports.Enabled"] = "true",
        ["Modules.HRMS.Enabled"] = "true",
        ["Modules.HRMS.Employees.Max"] = "200",
        ["Modules.HRMS.Attendance.Enabled"] = "true",
        ["Modules.HRMS.Performance.Enabled"] = "true",
        ["Modules.Inventory.Enabled"] = "true",
        ["Modules.Inventory.Products.Max"] = "2000",
        ["Modules.Inventory.Warehouses.Enabled"] = "true",
        ["Modules.Inventory.StockAlerts.Enabled"] = "true",
        ["Modules.Accounting.Enabled"] = "true",
        ["Modules.Accounting.Invoices.Max"] = "500",
        ["Modules.Accounting.MultiCurrency.Enabled"] = "true",
        ["Modules.Payroll.Enabled"] = "true",
        ["Modules.Payroll.Employees.Max"] = "200",
        ["Marketing.Support.Level"] = "Priority",
        ["Marketing.Support.ResponseTime"] = "8h",
        ["Marketing.Support.Channels"] = "Email, Chat",
        ["Marketing.SLA.Uptime"] = "99.9%",
        ["Marketing.Onboarding.Type"] = "Guided",
        ["Marketing.Training.Sessions"] = "3",
    };

    private static Dictionary<string, (string En, string Ar)> GetErpProLabels() => new()
    {
        ["Identity.Users.MaxPerTenant"] = ("Up to 50 Users", "حتى 50 مستخدم"),
        ["Modules.CRM.Contacts.Max"] = ("Up to 5,000 Contacts", "حتى 5,000 جهة اتصال"),
        ["Modules.HRMS.Employees.Max"] = ("Up to 200 Employees", "حتى 200 موظف"),
        ["Modules.Inventory.Products.Max"] = ("Up to 2,000 Products", "حتى 2,000 منتج"),
        ["Modules.Accounting.Invoices.Max"] = ("Up to 500 Invoices/mo", "حتى 500 فاتورة/شهر"),
        ["Marketing.Support.Level"] = ("Priority Support", "دعم ذو أولوية"),
        ["Marketing.Support.ResponseTime"] = ("8h Response", "استجابة خلال 8 ساعات"),
        ["Marketing.Training.Sessions"] = ("3 Training Sessions", "3 جلسات تدريبية"),
    };

    // ═══════════════════════════════════════════════════════════════
    //  ERP ULTIMATE — Everything unlimited
    // ═══════════════════════════════════════════════════════════════

    private static Dictionary<string, string> GetErpUltimateValues() => new()
    {
        ["Identity.Admins.Enabled"] = "true",
        ["Identity.Admins.MaxPerTenant"] = "-1",
        ["Identity.Users.Enabled"] = "true",
        ["Identity.Users.MaxPerTenant"] = "-1",
        ["Identity.Roles.Enabled"] = "true",
        ["Identity.Roles.MaxPerTenant"] = "-1",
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

    private static Dictionary<string, (string En, string Ar)> GetErpUltimateLabels() => new()
    {
        ["Identity.Admins.MaxPerTenant"] = ("Unlimited Admins", "مسؤولون بلا حدود"),
        ["Identity.Users.MaxPerTenant"] = ("Unlimited Users", "مستخدمون بلا حدود"),
        ["Modules.CRM.Contacts.Max"] = ("Unlimited Contacts", "جهات اتصال بلا حدود"),
        ["Modules.HRMS.Employees.Max"] = ("Unlimited Employees", "موظفون بلا حدود"),
        ["Modules.Inventory.Products.Max"] = ("Unlimited Products", "منتجات بلا حدود"),
        ["Modules.Accounting.Invoices.Max"] = ("Unlimited Invoices", "فواتير بلا حدود"),
        ["Modules.Payroll.Employees.Max"] = ("Unlimited Payroll", "رواتب بلا حدود"),
        ["Marketing.Support.Level"] = ("24/7 Premium Support", "دعم متميز على مدار الساعة"),
        ["Marketing.AccountManager"] = ("Dedicated Account Manager", "مدير حساب مخصص"),
        ["Marketing.Training.Sessions"] = ("Unlimited Training", "تدريب بلا حدود"),
        ["Marketing.SSO.Enabled"] = ("SSO & SAML", "تكامل SSO وSAML"),
    };

    // ═══════════════════════════════════════════════════════════════
    //  HEALTHCARE BASIC — Core clinical tools
    // ═══════════════════════════════════════════════════════════════

    private static Dictionary<string, string> GetHealthBasicValues() => new()
    {
        ["Identity.Admins.Enabled"] = "true",
        ["Identity.Admins.MaxPerTenant"] = "2",
        ["Identity.Users.Enabled"] = "true",
        ["Identity.Users.MaxPerTenant"] = "10",
        ["Identity.Roles.Enabled"] = "true",
        ["Identity.Roles.MaxPerTenant"] = "3",
        ["Modules.CRM.Enabled"] = "true",
        ["Modules.CRM.Contacts.Max"] = "300",
        ["Marketing.Support.Level"] = "Email",
        ["Marketing.Support.ResponseTime"] = "48h",
        ["Marketing.SLA.Uptime"] = "99.5%",
        ["Marketing.DataRetention"] = "1 year",
    };

    private static Dictionary<string, (string En, string Ar)> GetHealthBasicLabels() => new()
    {
        ["Identity.Users.MaxPerTenant"] = ("Up to 10 Staff", "حتى 10 موظفين"),
        ["Modules.CRM.Contacts.Max"] = ("Up to 300 Patients", "حتى 300 مريض"),
        ["Marketing.Support.Level"] = ("Email Support", "دعم بالبريد"),
        ["Marketing.DataRetention"] = ("1-Year Records", "سجلات لمدة سنة"),
    };

    // ═══════════════════════════════════════════════════════════════
    //  HEALTHCARE PRO — Full clinical suite
    // ═══════════════════════════════════════════════════════════════

    private static Dictionary<string, string> GetHealthProValues() => new()
    {
        ["Identity.Admins.Enabled"] = "true",
        ["Identity.Admins.MaxPerTenant"] = "10",
        ["Identity.Users.Enabled"] = "true",
        ["Identity.Users.MaxPerTenant"] = "50",
        ["Identity.Roles.Enabled"] = "true",
        ["Identity.Roles.MaxPerTenant"] = "10",
        ["Modules.CRM.Enabled"] = "true",
        ["Modules.CRM.Contacts.Max"] = "5000",
        ["Modules.CRM.Leads.Enabled"] = "true",
        ["Modules.HRMS.Enabled"] = "true",
        ["Modules.HRMS.Employees.Max"] = "100",
        ["Modules.HRMS.Attendance.Enabled"] = "true",
        ["Compliance.Enabled"] = "true",
        ["Marketing.Support.Level"] = "Priority",
        ["Marketing.Support.ResponseTime"] = "4h",
        ["Marketing.Support.Channels"] = "Email, Chat, Phone",
        ["Marketing.SLA.Uptime"] = "99.9%",
        ["Marketing.Onboarding.Type"] = "Guided",
        ["Marketing.Training.Sessions"] = "5",
        ["Marketing.DataRetention"] = "5 years",
        ["Marketing.Backup.Frequency"] = "Daily",
    };

    private static Dictionary<string, (string En, string Ar)> GetHealthProLabels() => new()
    {
        ["Identity.Users.MaxPerTenant"] = ("Up to 50 Staff", "حتى 50 موظفاً"),
        ["Modules.CRM.Contacts.Max"] = ("Up to 5,000 Patients", "حتى 5,000 مريض"),
        ["Modules.HRMS.Employees.Max"] = ("Up to 100 Clinical Staff", "حتى 100 طاقم طبي"),
        ["Marketing.Support.Level"] = ("Priority Medical Support", "دعم طبي ذو أولوية"),
        ["Marketing.Support.ResponseTime"] = ("4h Response", "استجابة خلال 4 ساعات"),
        ["Marketing.Training.Sessions"] = ("5 Training Sessions", "5 جلسات تدريبية"),
        ["Marketing.DataRetention"] = ("5-Year Medical Records", "سجلات طبية 5 سنوات"),
    };

    // ═══════════════════════════════════════════════════════════════
    //  HEALTHCARE ENTERPRISE — HIPAA/HL7, unlimited
    // ═══════════════════════════════════════════════════════════════

    private static Dictionary<string, string> GetHealthEnterpriseValues() => new()
    {
        ["Identity.Admins.Enabled"] = "true",
        ["Identity.Admins.MaxPerTenant"] = "-1",
        ["Identity.Users.Enabled"] = "true",
        ["Identity.Users.MaxPerTenant"] = "-1",
        ["Identity.Roles.Enabled"] = "true",
        ["Identity.Roles.MaxPerTenant"] = "-1",
        ["Identity.SecurityPage.Enabled"] = "true",
        ["Identity.2FA.Enabled"] = "true",
        ["Identity.Require2FA"] = "true",
        ["Modules.CRM.Enabled"] = "true",
        ["Modules.CRM.Contacts.Max"] = "-1",
        ["Modules.CRM.Leads.Enabled"] = "true",
        ["Modules.CRM.Reports.Enabled"] = "true",
        ["Modules.HRMS.Enabled"] = "true",
        ["Modules.HRMS.Employees.Max"] = "-1",
        ["Modules.HRMS.Payroll.Enabled"] = "true",
        ["Modules.HRMS.Attendance.Enabled"] = "true",
        ["Modules.HRMS.Performance.Enabled"] = "true",
        ["Modules.Accounting.Enabled"] = "true",
        ["Modules.Accounting.Invoices.Max"] = "-1",
        ["Compliance.Enabled"] = "true",
        ["Marketing.Support.Level"] = "Enterprise",
        ["Marketing.Support.ResponseTime"] = "30min",
        ["Marketing.Support.Channels"] = "Email, Chat, Phone, Video, On-site",
        ["Marketing.SLA.Uptime"] = "99.99%",
        ["Marketing.Onboarding.Type"] = "White-glove",
        ["Marketing.AccountManager"] = "true",
        ["Marketing.Training.Sessions"] = "Unlimited",
        ["Marketing.DataRetention"] = "Unlimited",
        ["Marketing.Backup.Frequency"] = "Real-time",
        ["Marketing.SSO.Enabled"] = "true",
    };

    private static Dictionary<string, (string En, string Ar)> GetHealthEnterpriseLabels() => new()
    {
        ["Identity.Admins.MaxPerTenant"] = ("Unlimited Admins", "مسؤولون بلا حدود"),
        ["Identity.Users.MaxPerTenant"] = ("Unlimited Staff", "طاقم بلا حدود"),
        ["Modules.CRM.Contacts.Max"] = ("Unlimited Patients", "مرضى بلا حدود"),
        ["Modules.HRMS.Employees.Max"] = ("Unlimited Clinical Staff", "طاقم طبي بلا حدود"),
        ["Marketing.Support.Level"] = ("24/7 Enterprise Support", "دعم مؤسسي على مدار الساعة"),
        ["Marketing.Support.ResponseTime"] = ("30min Response", "استجابة خلال 30 دقيقة"),
        ["Marketing.AccountManager"] = ("Dedicated Health Advisor", "مستشار صحي مخصص"),
        ["Marketing.Training.Sessions"] = ("Unlimited Training", "تدريب بلا حدود"),
        ["Marketing.DataRetention"] = ("Unlimited Medical Records", "سجلات طبية بلا حدود"),
        ["Marketing.SSO.Enabled"] = ("SSO, SAML & HIPAA", "SSO وSAML وHIPAA"),
    };

    // ═══════════════════════════════════════════════════════════════
    //  HIGHLIGHT DICTIONARIES — curated plan card features
    // ═══════════════════════════════════════════════════════════════

    private static Dictionary<string, int> GetErpStarterHighlights() => new()
    {
        ["Identity.Users.MaxPerTenant"] = 1,
        ["Modules.CRM.Contacts.Max"] = 2,
        ["Modules.Inventory.Products.Max"] = 3,
        ["Marketing.Support.Level"] = 4,
        ["Marketing.SLA.Uptime"] = 5,
    };

    private static Dictionary<string, int> GetErpProHighlights() => new()
    {
        ["Identity.Users.MaxPerTenant"] = 1,
        ["Modules.CRM.Contacts.Max"] = 2,
        ["Modules.HRMS.Employees.Max"] = 3,
        ["Modules.Inventory.Products.Max"] = 4,
        ["Modules.Accounting.Invoices.Max"] = 5,
        ["Marketing.Support.Level"] = 6,
        ["Marketing.Training.Sessions"] = 7,
    };

    private static Dictionary<string, int> GetErpUltimateHighlights() => new()
    {
        ["Identity.Users.MaxPerTenant"] = 1,
        ["Modules.CRM.Contacts.Max"] = 2,
        ["Modules.HRMS.Employees.Max"] = 3,
        ["Marketing.Support.Level"] = 4,
        ["Marketing.AccountManager"] = 5,
        ["Marketing.SSO.Enabled"] = 6,
        ["Marketing.Backup.Frequency"] = 7,
    };

    private static Dictionary<string, int> GetHealthBasicHighlights() => new()
    {
        ["Identity.Users.MaxPerTenant"] = 1,
        ["Modules.CRM.Contacts.Max"] = 2,
        ["Marketing.Support.Level"] = 3,
        ["Marketing.DataRetention"] = 4,
        ["Marketing.SLA.Uptime"] = 5,
    };

    private static Dictionary<string, int> GetHealthProHighlights() => new()
    {
        ["Identity.Users.MaxPerTenant"] = 1,
        ["Modules.CRM.Contacts.Max"] = 2,
        ["Modules.HRMS.Employees.Max"] = 3,
        ["Marketing.Support.Level"] = 4,
        ["Marketing.Training.Sessions"] = 5,
        ["Marketing.DataRetention"] = 6,
    };

    private static Dictionary<string, int> GetHealthEnterpriseHighlights() => new()
    {
        ["Identity.Users.MaxPerTenant"] = 1,
        ["Modules.CRM.Contacts.Max"] = 2,
        ["Modules.HRMS.Employees.Max"] = 3,
        ["Marketing.Support.Level"] = 4,
        ["Marketing.AccountManager"] = 5,
        ["Marketing.SSO.Enabled"] = 6,
        ["Marketing.DataRetention"] = 7,
    };
}
