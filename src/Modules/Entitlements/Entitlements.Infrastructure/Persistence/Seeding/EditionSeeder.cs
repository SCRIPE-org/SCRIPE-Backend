
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Persistence.Seeding;

/// <summary>
/// Seeds the 12 system editions (4 tiers × 3 categories) on application startup.
/// Uses upsert-by-stable-Name-key — safe to run multiple times (idempotent).
///
/// IMPORTANT — Internal Name key ≠ Display name (historical naming):
///   Name key              DisplayNameEn   TierLevel   Notes
///   ─────────────────     ─────────────   ─────────   ──────────────────────────────────────
///   {cat}-free            Free            0           Always-on, no billing
///   {cat}-standard        Pro             1           Monthly + yearly + 14-day trial
///   {cat}-enterprise      Ultra           2           Monthly + yearly + lifetime, no trial
///   {cat}-ultimate        Enterprise      3           Contact-sales only, no public price
///
/// Categories: general | erp | healthcare
///
/// Legacy editions (Name="Free", "Standard", "Enterprise") are soft-retired on first run.
///
/// Feature names MUST match exactly those in FeatureSeeder.
///
/// ┌──────────────────────────────────────────────────────────────────────────────┐
/// │  TIER MATRIX (by TierLevel)                                                   │
/// │  0 (Free)       → always-on, no billing, self-service, no trial              │
/// │  1 (Pro)        → monthly + yearly + trial (14d), Stripe syncable            │
/// │  2 (Ultra)      → monthly + yearly + lifetime + NO trial, Stripe syncable    │
/// │  3 (Enterprise) → contact-sales-only, no prices, not self-service-enabled    │
/// └──────────────────────────────────────────────────────────────────────────────┘
/// </summary>
public static class EditionSeeder
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var editionRepo  = scope.ServiceProvider.GetRequiredService<IEditionRepository>();
        var featureRepo  = scope.ServiceProvider.GetRequiredService<IFeatureRepository>();
        var priceRepo    = scope.ServiceProvider.GetRequiredService<IEditionPriceRepository>();
        var categoryRepo = scope.ServiceProvider.GetRequiredService<IEditionCategoryRepository>();
        var unitOfWork   = scope.ServiceProvider.GetRequiredService<IEntitlementsUnitOfWork>();
        var loggerFactory = scope.ServiceProvider.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger("EditionSeeder");

        // ── 1. Upsert Categories ──────────────────────────────────────────────
        var generalCategory    = await UpsertCategoryAsync(categoryRepo, "general",    "General",    "عام",                   iconKey: "building-2",   "General-purpose SaaS platform.",               descriptionAr: "منصة SaaS متعددة الأغراض.",                         sortOrder: 1);
        var erpCategory        = await UpsertCategoryAsync(categoryRepo, "erp",        "ERP Suite",  "مجموعة تخطيط الموارد", iconKey: "factory",       "End-to-end ERP with finance, HR, and inventory.", descriptionAr: "نظام ERP متكامل مع التمويل والموارد البشرية والمخزون.", sortOrder: 2);
        var healthcareCategory = await UpsertCategoryAsync(categoryRepo, "healthcare", "Healthcare", "الرعاية الصحية",         iconKey: "heart-pulse",  "Clinical, compliance, and patient management.",   descriptionAr: "إدارة عيادية ومتوافقة ورعاية المرضى.",               sortOrder: 3);
        await unitOfWork.SaveChangesAsync();

        // ── 2. Retire legacy editions (Free / Standard / Enterprise) ─────────
        await RetireLegacyEditionsAsync(editionRepo, unitOfWork, logger);

        // ── 3. Load feature catalog ───────────────────────────────────────────
        var allFeatures   = await featureRepo.GetAllAsync();
        var featureByName = allFeatures.Where(f => !f.IsDeleted).ToDictionary(f => f.Name, f => f);

        // ── 4. Upsert all 12 system editions ──────────────────────────────────
        int created = 0, updated = 0;

        // ── General Category ──
        var (gFree, c0) = await UpsertEditionAsync(editionRepo, unitOfWork,
            name: "general-free", displayNameEn: "Free", displayNameAr: "مجاني",
            tagline: "Get started for free",
            description: "Free plan with limited features. Perfect for evaluation.",
            tierLevel: 0, category: generalCategory,
            allowMonthly: false, allowYearly: false, allowLifetime: false, allowTrial: false,
            isSelfService: true, isContactSalesOnly: false,
            recommendationLabels: null,
            features: GetFreeFeatureValues(featureByName));
        if (c0) created++; else updated++;

        var (gStandard, c1) = await UpsertEditionAsync(editionRepo, unitOfWork,
            name: "general-standard", displayNameEn: "Pro", displayNameAr: "برو",
            tagline: "Scale your business",
            description: "Pro plan with generous quotas and most features enabled.",
            tierLevel: 1, category: generalCategory,
            allowMonthly: true, allowYearly: true, allowLifetime: false, allowTrial: true,
            isSelfService: true, isContactSalesOnly: false,
            recommendationLabels: "[\"Most Popular\"]",
            features: GetStandardFeatureValues(featureByName));
        if (c1) created++; else updated++;

        var (gEnterprise, c2) = await UpsertEditionAsync(editionRepo, unitOfWork,
            name: "general-enterprise", displayNameEn: "Ultra", displayNameAr: "الترا",
            tagline: "Unlimited power for enterprises",
            description: "Full-featured business plan with unlimited quotas, all modules, all security, and multi-level tenancy.",
            tierLevel: 2, category: generalCategory,
            allowMonthly: true, allowYearly: true, allowLifetime: true, allowTrial: false,
            isSelfService: true, isContactSalesOnly: false,
            recommendationLabels: "[\"Best Value\"]",
            features: GetEnterpriseFeatureValues(featureByName));
        if (c2) created++; else updated++;

        var (gUltimate, c3) = await UpsertEditionAsync(editionRepo, unitOfWork,
            name: "general-ultimate", displayNameEn: "Enterprise", displayNameAr: "المؤسسات المتميزة",
            tagline: "Custom solutions for large organisations",
            description: "Fully customised — contact sales for a tailored package.",
            tierLevel: 3, category: generalCategory,
            allowMonthly: false, allowYearly: false, allowLifetime: false, allowTrial: false,
            isSelfService: false, isContactSalesOnly: true,
            recommendationLabels: null,
            features: GetEnterpriseFeatureValues(featureByName));
        if (c3) created++; else updated++;

        // ── ERP Category ──
        var (eFree, c4) = await UpsertEditionAsync(editionRepo, unitOfWork,
            name: "erp-free", displayNameEn: "ERP Free", displayNameAr: "ERP مجاني",
            tagline: "Start your ERP journey for free",
            description: "Free ERP plan with core inventory and HR. Ideal for evaluation.",
            tierLevel: 0, category: erpCategory,
            allowMonthly: false, allowYearly: false, allowLifetime: false, allowTrial: false,
            isSelfService: true, isContactSalesOnly: false,
            recommendationLabels: null,
            features: GetErpFreeFeatureValues(featureByName));
        if (c4) created++; else updated++;

        var (eStandard, c5) = await UpsertEditionAsync(editionRepo, unitOfWork,
            name: "erp-standard", displayNameEn: "ERP Pro", displayNameAr: "ERP برو",
            tagline: "Full ERP for growing businesses",
            description: "ERP Pro plan with finance, HR, inventory, and payroll.",
            tierLevel: 1, category: erpCategory,
            allowMonthly: true, allowYearly: true, allowLifetime: false, allowTrial: true,
            isSelfService: true, isContactSalesOnly: false,
            recommendationLabels: "[\"Most Popular\"]",
            features: GetErpStandardFeatureValues(featureByName));
        if (c5) created++; else updated++;

        var (eEnterprise, c6) = await UpsertEditionAsync(editionRepo, unitOfWork,
            name: "erp-enterprise", displayNameEn: "ERP Ultra", displayNameAr: "ERP الترا",
            tagline: "Business ERP with unlimited scale",
            description: "Full ERP suite — unlimited employees, unlimited payroll, advanced reporting.",
            tierLevel: 2, category: erpCategory,
            allowMonthly: true, allowYearly: true, allowLifetime: true, allowTrial: false,
            isSelfService: true, isContactSalesOnly: false,
            recommendationLabels: "[\"Best Value\"]",
            features: GetEnterpriseFeatureValues(featureByName));
        if (c6) created++; else updated++;

        var (eUltimate, c7) = await UpsertEditionAsync(editionRepo, unitOfWork,
            name: "erp-ultimate", displayNameEn: "ERP Enterprise", displayNameAr: "ERP المؤسسات المتميزة",
            tagline: "Custom ERP for enterprises",
            description: "Contact sales for a fully tailored ERP package.",
            tierLevel: 3, category: erpCategory,
            allowMonthly: false, allowYearly: false, allowLifetime: false, allowTrial: false,
            isSelfService: false, isContactSalesOnly: true,
            recommendationLabels: null,
            features: GetEnterpriseFeatureValues(featureByName));
        if (c7) created++; else updated++;

        // ── Healthcare Category ──
        var (hFree, c8) = await UpsertEditionAsync(editionRepo, unitOfWork,
            name: "healthcare-free", displayNameEn: "Healthcare Free", displayNameAr: "رعاية صحية مجانية",
            tagline: "Start your healthcare journey for free",
            description: "Free healthcare plan with patient management basics.",
            tierLevel: 0, category: healthcareCategory,
            allowMonthly: false, allowYearly: false, allowLifetime: false, allowTrial: false,
            isSelfService: true, isContactSalesOnly: false,
            recommendationLabels: null,
            features: GetFreeFeatureValues(featureByName));
        if (c8) created++; else updated++;

        var (hStandard, c9) = await UpsertEditionAsync(editionRepo, unitOfWork,
            name: "healthcare-standard", displayNameEn: "Healthcare Pro", displayNameAr: "رعاية صحية برو",
            tagline: "Full-featured healthcare platform",
            description: "Healthcare Pro plan with clinical, compliance, and patient management modules.",
            tierLevel: 1, category: healthcareCategory,
            allowMonthly: true, allowYearly: true, allowLifetime: false, allowTrial: true,
            isSelfService: true, isContactSalesOnly: false,
            recommendationLabels: "[\"Most Popular\"]",
            features: GetStandardFeatureValues(featureByName));
        if (c9) created++; else updated++;

        var (hEnterprise, c10) = await UpsertEditionAsync(editionRepo, unitOfWork,
            name: "healthcare-enterprise", displayNameEn: "Healthcare Ultra", displayNameAr: "رعاية صحية الترا",
            tagline: "Business healthcare with unlimited scale",
            description: "Unlimited scale healthcare — multi-clinic tenancy, full compliance, audit.",
            tierLevel: 2, category: healthcareCategory,
            allowMonthly: true, allowYearly: true, allowLifetime: true, allowTrial: false,
            isSelfService: true, isContactSalesOnly: false,
            recommendationLabels: "[\"Best Value\"]",
            features: GetEnterpriseFeatureValues(featureByName));
        if (c10) created++; else updated++;

        var (hUltimate, c11) = await UpsertEditionAsync(editionRepo, unitOfWork,
            name: "healthcare-ultimate", displayNameEn: "Healthcare Enterprise", displayNameAr: "رعاية صحية للمؤسسات المتميزة",
            tagline: "Custom healthcare solutions",
            description: "Contact sales for a tailored healthcare package.",
            tierLevel: 3, category: healthcareCategory,
            allowMonthly: false, allowYearly: false, allowLifetime: false, allowTrial: false,
            isSelfService: false, isContactSalesOnly: true,
            recommendationLabels: null,
            features: GetEnterpriseFeatureValues(featureByName));
        if (c11) created++; else updated++;

        // ── 5. Set FallbackEditionId (Standard/Enterprise/Ultimate → Free within each category) ──
        await SetFallbackAsync(editionRepo, unitOfWork, gStandard,   gFree);
        await SetFallbackAsync(editionRepo, unitOfWork, gEnterprise,  gFree);
        await SetFallbackAsync(editionRepo, unitOfWork, gUltimate,    gFree);
        await SetFallbackAsync(editionRepo, unitOfWork, eStandard,    eFree);
        await SetFallbackAsync(editionRepo, unitOfWork, eEnterprise,  eFree);
        await SetFallbackAsync(editionRepo, unitOfWork, eUltimate,    eFree);
        await SetFallbackAsync(editionRepo, unitOfWork, hStandard,    hFree);
        await SetFallbackAsync(editionRepo, unitOfWork, hEnterprise,  hFree);
        await SetFallbackAsync(editionRepo, unitOfWork, hUltimate,    hFree);

        // ── 6. Upsert prices (Standard + Enterprise × 3 currencies × Monthly + Yearly) ──
        // Prices: keyed on (EditionId, Currency, BillingCycle) — upserted, not duplicated.
        // Free and Ultimate editions: no price rows (absence = free / contact-sales).
        // Enterprise gets Lifetime rows. Standard does NOT.

        var pricedEditions = new[]
        {
            // General
            (Edition: gStandard,   Monthly_USD: 49m,  Yearly_USD: 490m,  Lifetime_USD: (decimal?)null, Monthly_EUR: 45m,  Yearly_EUR: 450m,  Lifetime_EUR: (decimal?)null, Monthly_SAR: 184m,  Yearly_SAR: 1840m,  Lifetime_SAR: (decimal?)null,  Monthly_EGP: 2490m,  Yearly_EGP: 24900m,  Lifetime_EGP: (decimal?)null),
            (Edition: gEnterprise, Monthly_USD: 99m,  Yearly_USD: 990m,  Lifetime_USD: 1990m,           Monthly_EUR: 89m,  Yearly_EUR: 890m,  Lifetime_EUR: 1790m,          Monthly_SAR: 371m,  Yearly_SAR: 3710m,  Lifetime_SAR: 7460m,           Monthly_EGP: 4990m,  Yearly_EGP: 49900m,  Lifetime_EGP: 99900m),
            // ERP
            (Edition: eStandard,   Monthly_USD: 79m,  Yearly_USD: 790m,  Lifetime_USD: (decimal?)null, Monthly_EUR: 72m,  Yearly_EUR: 720m,  Lifetime_EUR: (decimal?)null, Monthly_SAR: 296m,  Yearly_SAR: 2960m,  Lifetime_SAR: (decimal?)null,  Monthly_EGP: 3990m,  Yearly_EGP: 39900m,  Lifetime_EGP: (decimal?)null),
            (Edition: eEnterprise, Monthly_USD: 149m, Yearly_USD: 1490m, Lifetime_USD: 2990m,           Monthly_EUR: 135m, Yearly_EUR: 1350m, Lifetime_EUR: 2700m,          Monthly_SAR: 559m,  Yearly_SAR: 5590m,  Lifetime_SAR: 11200m,          Monthly_EGP: 7490m,  Yearly_EGP: 74900m,  Lifetime_EGP: 149900m),
            // Healthcare
            (Edition: hStandard,   Monthly_USD: 89m,  Yearly_USD: 890m,  Lifetime_USD: (decimal?)null, Monthly_EUR: 81m,  Yearly_EUR: 810m,  Lifetime_EUR: (decimal?)null, Monthly_SAR: 334m,  Yearly_SAR: 3340m,  Lifetime_SAR: (decimal?)null,  Monthly_EGP: 4490m,  Yearly_EGP: 44900m,  Lifetime_EGP: (decimal?)null),
            (Edition: hEnterprise, Monthly_USD: 169m, Yearly_USD: 1690m, Lifetime_USD: 3390m,           Monthly_EUR: 154m, Yearly_EUR: 1540m, Lifetime_EUR: 3080m,          Monthly_SAR: 634m,  Yearly_SAR: 6340m,  Lifetime_SAR: 12700m,          Monthly_EGP: 8490m,  Yearly_EGP: 84900m,  Lifetime_EGP: 169900m),
        };

        foreach (var (edition, mUSD, yUSD, lUSD, mEUR, yEUR, lEUR, mSAR, ySAR, lSAR, mEGP, yEGP, lEGP) in pricedEditions)
        {
            await priceRepo.UpsertAsync(MakePrice(edition.Id, Currency.USD, BillingCycle.Monthly,  mUSD));
            await priceRepo.UpsertAsync(MakePrice(edition.Id, Currency.USD, BillingCycle.Yearly,   yUSD));
            await priceRepo.UpsertAsync(MakePrice(edition.Id, Currency.EUR, BillingCycle.Monthly,  mEUR));
            await priceRepo.UpsertAsync(MakePrice(edition.Id, Currency.EUR, BillingCycle.Yearly,   yEUR));
            await priceRepo.UpsertAsync(MakePrice(edition.Id, Currency.SAR, BillingCycle.Monthly,  mSAR));
            await priceRepo.UpsertAsync(MakePrice(edition.Id, Currency.SAR, BillingCycle.Yearly,   ySAR));
            await priceRepo.UpsertAsync(MakePrice(edition.Id, Currency.EGP, BillingCycle.Monthly,  mEGP));
            await priceRepo.UpsertAsync(MakePrice(edition.Id, Currency.EGP, BillingCycle.Yearly,   yEGP));
            if (lUSD.HasValue) await priceRepo.UpsertAsync(MakePrice(edition.Id, Currency.USD, BillingCycle.Lifetime, lUSD.Value));
            if (lEUR.HasValue) await priceRepo.UpsertAsync(MakePrice(edition.Id, Currency.EUR, BillingCycle.Lifetime, lEUR.Value));
            if (lSAR.HasValue) await priceRepo.UpsertAsync(MakePrice(edition.Id, Currency.SAR, BillingCycle.Lifetime, lSAR.Value));
            if (lEGP.HasValue) await priceRepo.UpsertAsync(MakePrice(edition.Id, Currency.EGP, BillingCycle.Lifetime, lEGP.Value));
        }

        await unitOfWork.SaveChangesAsync();

        logger.LogInformation(
            "EditionSeeder: complete — {Created} created, {Updated} updated (12 editions across 3 categories). " +
            "General: Free/Pro/Ultra/Enterprise; ERP: Free/Pro/Ultra/Enterprise; Healthcare: Free/Pro/Ultra/Enterprise. " +
            "Prices seeded: USD, EUR, SAR, EGP (strategic hand-set).",
            created, updated);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static async Task<EditionCategory> UpsertCategoryAsync(
        IEditionCategoryRepository repo,
        string name, string displayNameEn, string displayNameAr,
        string iconKey, string description, string? descriptionAr, int sortOrder)
    {
        var existing = await repo.GetByNameAsync(name);
        if (existing is not null)
        {
            // Update all mutable fields in case of text/icon change
            existing.DisplayNameEn = displayNameEn;
            existing.DisplayNameAr = displayNameAr;
            existing.Description   = description;
            existing.DescriptionAr = descriptionAr;
            existing.IconKey       = iconKey;
            existing.SortOrder     = sortOrder;
            existing.IsSystem      = true;
            repo.Update(existing);
            return existing;
        }

        var category = new EditionCategory
        {
            Id            = Guid.NewGuid(),
            Name          = name,
            DisplayNameEn = displayNameEn,
            DisplayNameAr = displayNameAr,
            Description   = description,
            DescriptionAr = descriptionAr,
            IconKey       = iconKey,
            SortOrder     = sortOrder,
            IsSystem      = true,
            IsActive      = true,
        };
        await repo.AddAsync(category);
        return category;
    }

    private static async Task RetireLegacyEditionsAsync(
        IEditionRepository repo,
        IEntitlementsUnitOfWork unitOfWork,
        ILogger logger)
    {
        // Legacy keys: pre-redesign editions with single-word names
        string[] legacyNames = ["Free", "Standard", "Enterprise"];
        foreach (var name in legacyNames)
        {
            // Use tracked FindAsync by exact name to avoid untracked entity graph mapping issues
            var items = await repo.FindAsync(e => e.Name == name && e.IsSystem && !e.IsRetired);
            foreach (var edition in items)
            {
                edition.IsRetired            = true;
                edition.IsSelfServiceEnabled = false;
                repo.Update(edition);
                logger.LogInformation("EditionSeeder: Retired legacy edition '{Name}' (Id={Id})", name, edition.Id);
            }
        }
        await unitOfWork.SaveChangesAsync();
    }

    private static async Task<(Edition Edition, bool WasCreated)> UpsertEditionAsync(
        IEditionRepository repo,
        IEntitlementsUnitOfWork unitOfWork,
        string name, string displayNameEn, string displayNameAr,
        string tagline, string description,
        int tierLevel, EditionCategory category,
        bool allowMonthly, bool allowYearly, bool allowLifetime, bool allowTrial,
        bool isSelfService, bool isContactSalesOnly,
        string? recommendationLabels,
        List<EditionFeature> features)
    {
        // Use tracked FindAsync by exact name so EF Core tracks the returned instance,
        // preventing tracking conflict exceptions when navigation properties like FallbackEdition are updated.
        var items = await repo.FindAsync(e => e.Name == name && e.IsSystem);
        var existing = items.FirstOrDefault();

        if (existing is not null)
        {
            // Update mutable fields (never change the Name key or Id)
            existing.DisplayNameEn        = displayNameEn;
            existing.DisplayNameAr        = displayNameAr;
            existing.Tagline              = tagline;
            existing.Description          = description;
            existing.TierLevel            = tierLevel;
            existing.AllowMonthly         = allowMonthly;
            existing.AllowYearly          = allowYearly;
            existing.AllowLifetime        = allowLifetime;
            existing.AllowTrial           = allowTrial;
            existing.TrialDurationDays    = allowTrial ? 14 : 0;
            existing.IsSelfServiceEnabled = isSelfService;
            existing.IsContactSalesOnly   = isContactSalesOnly;
            existing.IsRetired            = false;   // Re-activate if it was accidentally retired
            existing.RecommendationLabels = recommendationLabels;
            existing.EditionCategoryId    = category.Id;
            repo.Update(existing);
            return (existing, false);
        }

        // Create new edition
        var id = Guid.NewGuid();
        foreach (var f in features) f.EditionId = id;

        var edition = new Edition
        {
            Id                    = id,
            Name                  = name,
            DisplayNameEn         = displayNameEn,
            DisplayNameAr         = displayNameAr,
            Tagline               = tagline,
            Description           = description,
            TierLevel             = tierLevel,
            AllowMonthly          = allowMonthly,
            AllowYearly           = allowYearly,
            AllowLifetime         = allowLifetime,
            AllowTrial            = allowTrial,
            TrialDurationDays     = allowTrial ? 14 : 0,
            TrialIsFree           = true,
            TrialDiscountPercent  = 100,
            IsSystem              = true,
            IsRetired             = false,
            IsSelfServiceEnabled  = isSelfService,
            IsContactSalesOnly    = isContactSalesOnly,
            RecommendationLabels  = recommendationLabels,
            EditionCategoryId     = category.Id,
            Features              = features,
        };
        await repo.AddAsync(edition);
        await unitOfWork.SaveChangesAsync();
        return (edition, true);
    }

    private static async Task SetFallbackAsync(
        IEditionRepository repo,
        IEntitlementsUnitOfWork unitOfWork,
        Edition edition,
        Edition fallback)
    {
        if (edition.FallbackEditionId == fallback.Id) return;   // Already set
        edition.FallbackEditionId = fallback.Id;
        repo.Update(edition);
        await unitOfWork.SaveChangesAsync();
    }

    private static EditionPrice MakePrice(Guid editionId, Currency currency, BillingCycle cycle, decimal amount) =>
        new()
        {
            Id           = Guid.NewGuid(),
            EditionId    = editionId,
            Currency     = currency,
            BillingCycle = cycle,
            Amount       = amount,
        };

    // ── ERP-specific feature overrides ────────────────────────────────────────
    //
    // ERP Free = General Free + core ERP module flags turned on
    // ERP Standard = General Standard + all 5 business modules enabled

    private static List<EditionFeature> GetErpFreeFeatureValues(Dictionary<string, Feature> features)
    {
        var values = GetFreeFeatureOverrides();
        // Enable core ERP modules at free quota
        values["Modules.Inventory.Enabled"] = "true";
        values["Modules.Inventory.Products.Max"] = "50";
        values["Modules.HRMS.Enabled"] = "true";
        values["Modules.HRMS.Employees.Max"] = "10";
        return BuildFeatures(features, values);
    }

    private static List<EditionFeature> GetErpStandardFeatureValues(Dictionary<string, Feature> features)
    {
        var values = GetStandardFeatureOverrides();
        // Enable all 5 business modules at standard quotas
        values["Modules.CRM.Enabled"] = "true";
        values["Modules.CRM.Contacts.Max"] = "1000";
        values["Modules.CRM.Leads.Enabled"] = "true";
        values["Modules.CRM.Pipelines.Enabled"] = "true";
        values["Modules.CRM.Reports.Enabled"] = "true";
        values["Modules.HRMS.Enabled"] = "true";
        values["Modules.HRMS.Employees.Max"] = "100";
        values["Modules.HRMS.Payroll.Enabled"] = "true";
        values["Modules.HRMS.Attendance.Enabled"] = "true";
        values["Modules.HRMS.Performance.Enabled"] = "true";
        values["Modules.Inventory.Enabled"] = "true";
        values["Modules.Inventory.Products.Max"] = "5000";
        values["Modules.Inventory.Warehouses.Enabled"] = "true";
        values["Modules.Inventory.StockAlerts.Enabled"] = "true";
        values["Modules.Inventory.Reports.Enabled"] = "true";
        values["Modules.Accounting.Enabled"] = "true";
        values["Modules.Accounting.Invoices.Max"] = "1000";
        values["Modules.Accounting.MultiCurrency.Enabled"] = "true";
        values["Modules.Accounting.TaxReporting.Enabled"] = "true";
        values["Modules.Accounting.Reports.Enabled"] = "true";
        values["Modules.Payroll.Enabled"] = "true";
        values["Modules.Payroll.Employees.Max"] = "100";
        values["Modules.Payroll.DirectDeposit.Enabled"] = "true";
        values["Modules.Payroll.TaxFiling.Enabled"] = "true";
        values["Modules.Payroll.Reports.Enabled"] = "true";

        var labels = GetStandardDisplayLabels();
        labels["Modules.HRMS.Employees.Max"] = ("Up to 100 Employees", "حتى 100 موظف");
        labels["Modules.Inventory.Products.Max"] = ("Up to 5,000 Products", "حتى 5,000 منتج");

        var highlights = GetStandardHighlights();
        highlights["Modules.HRMS.Employees.Max"] = 3;
        highlights["Modules.Inventory.Products.Max"] = 4;

        return BuildFeatures(features, values, labels, highlights);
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

    /// <summary>Returns the mutable Free tier feature dictionary (for category-specific modification).</summary>
    private static Dictionary<string, string> GetFreeFeatureOverrides()
    {
        return new Dictionary<string, string>
        {
            ["Identity.Admins.Enabled"] = "true",
            ["Identity.Admins.MaxPerTenant"] = "2",
            ["Identity.Admins.Transfer.Enabled"] = "false",
            ["Identity.Admins.ResetPassword.Enabled"] = "true",
            ["Identity.Users.Enabled"] = "true",
            ["Identity.Users.MaxPerTenant"] = "5",
            ["Identity.Users.Unlock.Enabled"] = "false",
            ["Identity.Roles.Enabled"] = "true",
            ["Identity.Roles.MaxPerTenant"] = "2",
            ["Identity.Roles.Clone.Enabled"] = "false",
            ["Identity.UserGroups.Enabled"] = "false",
            ["Identity.UserGroups.MaxPerTenant"] = "0",
            ["Identity.UserGroups.Restrictions.Enabled"] = "false",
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
            ["Identity.IdentityProviders.Enabled"] = "false",
            ["Identity.IdentityProviders.MaxPerTenant"] = "0",
            ["Identity.OAuthApps.Enabled"] = "false",
            ["Identity.OAuthApps.MaxPerTenant"] = "0",
            ["Identity.Audit.Enabled"] = "false",
            ["Identity.Audit.RetentionDays"] = "0",
            ["Identity.Audit.Export.Enabled"] = "false",
            ["Identity.RecycleBin.Enabled"] = "false",
            ["Identity.Notifications.Enabled"] = "false",
            ["Identity.Notifications.MaxPerDay"] = "0",
            ["Identity.MenuCustomization.Enabled"] = "false",
            ["Identity.Dashboard.Enabled"] = "true",
            ["Identity.Dashboard.ExportReports.Enabled"] = "false",
            ["Identity.ThemeMarketplace.Enabled"] = "false",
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
            ["Communication.Enabled"] = "false",
            ["Communication.EmailTemplates.Enabled"] = "false",
            ["Communication.EmailTemplates.MaxPerTenant"] = "0",
            ["Communication.ManualEmails.Enabled"] = "false",
            ["Communication.ManualEmails.MaxPerDay"] = "0",
            ["Communication.BulkEmails.Enabled"] = "false",
            ["Communication.Notifications.Enabled"] = "false",
            ["Communication.Webhooks.Enabled"] = "false",
            ["Communication.Webhooks.MaxPerTenant"] = "0",
            ["Media.Enabled"] = "false",
            ["Media.MaxStorageMB"] = "0",
            ["Media.MaxFileSizeMB"] = "0",
            ["Media.ImageProcessing.Enabled"] = "false",
            ["Media.AllowedTypes"] = " ",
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
            ["Entitlements.TenantPlans.Enabled"] = "false",
            ["Entitlements.TenantPlans.MaxPerTenant"] = "0",
            ["Entitlements.UserSubscriptions.Enabled"] = "false",
            ["Entitlements.UserSubscriptions.MaxPerTenant"] = "0",
            ["Plugins.Enabled"] = "false",
            ["Plugins.MaxInstalled"] = "0",
            ["Plugins.Tier1Access"] = "false",
            ["Plugins.MarketplaceBrowse"] = "false",
            ["Plugins.MarketplaceInstall"] = "false",
            ["Plugins.CustomDevelop"] = "false",
            ["Marketplace.Enabled"] = "false",
            ["Marketplace.SubmitApps"] = "false",
            ["Marketplace.Monetization"] = "false",
            ["Marketplace.MaxListings"] = "0",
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
    }

    /// <summary>Returns the mutable Standard tier feature dictionary (for category-specific modification).</summary>
    private static Dictionary<string, string> GetStandardFeatureOverrides()
    {
        return new Dictionary<string, string>
        {
            ["Identity.Admins.Enabled"] = "true",
            ["Identity.Admins.MaxPerTenant"] = "25",
            ["Identity.Admins.Transfer.Enabled"] = "false",
            ["Identity.Admins.ResetPassword.Enabled"] = "true",
            ["Identity.Users.Enabled"] = "true",
            ["Identity.Users.MaxPerTenant"] = "100",
            ["Identity.Users.Unlock.Enabled"] = "true",
            ["Identity.Roles.Enabled"] = "true",
            ["Identity.Roles.MaxPerTenant"] = "10",
            ["Identity.Roles.Clone.Enabled"] = "true",
            ["Identity.UserGroups.Enabled"] = "true",
            ["Identity.UserGroups.MaxPerTenant"] = "10",
            ["Identity.UserGroups.Restrictions.Enabled"] = "true",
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
            ["Identity.IdentityProviders.Enabled"] = "true",
            ["Identity.IdentityProviders.MaxPerTenant"] = "2",
            ["Identity.OAuthApps.Enabled"] = "true",
            ["Identity.OAuthApps.MaxPerTenant"] = "5",
            ["Identity.Audit.Enabled"] = "true",
            ["Identity.Audit.RetentionDays"] = "90",
            ["Identity.Audit.Export.Enabled"] = "true",
            ["Identity.RecycleBin.Enabled"] = "true",
            ["Identity.Notifications.Enabled"] = "true",
            ["Identity.Notifications.MaxPerDay"] = "500",
            ["Identity.MenuCustomization.Enabled"] = "true",
            ["Identity.Dashboard.Enabled"] = "true",
            ["Identity.Dashboard.ExportReports.Enabled"] = "true",
            ["Identity.ThemeMarketplace.Enabled"] = "true",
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
            ["Tenancy.Enabled"] = "true",
            ["Tenancy.MaxDirectChildren"] = "3",
            ["Tenancy.MaxDepth"] = "1",
            ["Tenancy.RetailerEditions"] = "false",
            ["Tenancy.MaxRetailEditions"] = "0",
            ["Identity.AdminPoolMode"] = "shared",
            ["Identity.TotalAdminPool"] = "25",
            ["Identity.TotalTenantPool"] = "100",
            ["Tenancy.Settings.Enabled"] = "true",
            ["Tenancy.Management.Enabled"] = "true",
            ["Tenancy.PermissionCustomize.Enabled"] = "true",
            ["Tenancy.Logo.Enabled"] = "true",
            ["Tenancy.Branding.Enabled"] = "true",
            ["Tenancy.CustomDomain.Enabled"] = "true",
            ["Tenancy.MaxCustomDomains"] = "-1",
            ["Communication.Enabled"] = "true",
            ["Communication.EmailTemplates.Enabled"] = "true",
            ["Communication.EmailTemplates.MaxPerTenant"] = "20",
            ["Communication.ManualEmails.Enabled"] = "true",
            ["Communication.ManualEmails.MaxPerDay"] = "500",
            ["Communication.BulkEmails.Enabled"] = "true",
            ["Communication.Notifications.Enabled"] = "true",
            ["Communication.Webhooks.Enabled"] = "true",
            ["Communication.Webhooks.MaxPerTenant"] = "5",
            ["Media.Enabled"] = "true",
            ["Media.MaxStorageMB"] = "10240",
            ["Media.MaxFileSizeMB"] = "50",
            ["Media.ImageProcessing.Enabled"] = "true",
            ["Media.AllowedTypes"] = "image/*,video/*,application/pdf",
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
            ["Entitlements.TenantPlans.Enabled"] = "false",
            ["Entitlements.TenantPlans.MaxPerTenant"] = "0",
            ["Entitlements.UserSubscriptions.Enabled"] = "false",
            ["Entitlements.UserSubscriptions.MaxPerTenant"] = "0",
            ["Plugins.Enabled"] = "true",
            ["Plugins.MaxInstalled"] = "5",
            ["Plugins.Tier1Access"] = "true",
            ["Plugins.MarketplaceBrowse"] = "true",
            ["Plugins.MarketplaceInstall"] = "true",
            ["Plugins.CustomDevelop"] = "false",
            ["Marketplace.Enabled"] = "true",
            ["Marketplace.SubmitApps"] = "false",
            ["Marketplace.Monetization"] = "false",
            ["Marketplace.MaxListings"] = "0",
            ["Compliance.Enabled"] = "true",
            ["Compliance.ConsentManagement.Enabled"] = "true",
            ["Compliance.Dsr.Enabled"] = "true",
            ["Compliance.Dsr.MaxActivePerTenant"] = "-1",
            ["Compliance.Dsr.SlaHours"] = "72",
            ["Compliance.Retention.Enabled"] = "true",
            ["Compliance.DataInventory.Enabled"] = "true",
            ["Compliance.Reports.Enabled"] = "true",
            ["Compliance.Reports.MaxPerMonth"] = "-1",
            ["Compliance.Regulations.MaxPerTenant"] = "-1",
            ["Compliance.AutoDsrExecution.Enabled"] = "true",
            ["Compliance.ConsentExpiry.Enabled"] = "true",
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
    }

    /// <summary>Returns the Standard tier display labels dictionary (mutable copy).</summary>
    private static Dictionary<string, (string En, string Ar)> GetStandardDisplayLabels() =>
        new()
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

    /// <summary>Returns the Standard tier highlights dictionary (mutable copy).</summary>
    private static Dictionary<string, int> GetStandardHighlights() =>
        new()
        {
            ["Identity.Admins.MaxPerTenant"] = 1,
            ["Identity.Users.MaxPerTenant"] = 2,
            ["Modules.CRM.Contacts.Max"] = 3,
            ["Modules.HRMS.Employees.Max"] = 4,
            ["Marketing.Support.Level"] = 5,
            ["Marketing.SLA.Uptime"] = 6,
            ["Marketing.Backup.Frequency"] = 7,
        };

    // ═══════════════════════════════════════════════════════════════════════
    //  CORE BUILD HELPER
    // ═══════════════════════════════════════════════════════════════════════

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
            var value = overrides.TryGetValue(name, out var overrideValue)
                ? overrideValue
                : GetDisabledDefault(feature.ValueType);

            var ef = new EditionFeature
            {
                Id        = Guid.NewGuid(),
                FeatureId = feature.Id,
                Value     = value,
                IsActive  = true,
            };

            if (displayLabels != null && displayLabels.TryGetValue(name, out var label))
            {
                ef.DisplayLabelEn = label.En;
                ef.DisplayLabelAr = label.Ar;
            }

            if (highlights != null && highlights.TryGetValue(name, out var order))
            {
                ef.IsHighlight    = true;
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
            _                        => "",
        };
}
