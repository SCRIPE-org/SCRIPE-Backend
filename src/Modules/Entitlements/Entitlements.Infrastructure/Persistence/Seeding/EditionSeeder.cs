// FILE-EXCEPTION: file length

using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Entitlements.Infrastructure.Persistence.Seeding;

/// <summary>
/// Seeds the 16 system editions (4 tiers × 4 categories) on application startup.
/// Uses upsert-by-stable-Name-key — safe to run multiple times (idempotent).
///
/// IMPORTANT — Internal Name key aligns with display name:
///   Name key              DisplayNameEn   TierLevel   Notes
///   ─────────────────     ─────────────   ─────────   ──────────────────────────────────────
///   {cat}-free            Free            0           Always-on, no billing
///   {cat}-pro             Pro             1           Monthly + yearly + 14-day trial
///   {cat}-ultra           Ultra           2           Monthly + yearly + lifetime, no trial
///   {cat}-enterprise      Enterprise      3           Contact-sales only, no public price
///
/// Categories: general | erp | healthcare | sports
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
        var editionRepo = scope.ServiceProvider.GetRequiredService<IEditionRepository>();
        var featureRepo = scope.ServiceProvider.GetRequiredService<IFeatureRepository>();
        var priceRepo = scope.ServiceProvider.GetRequiredService<IEditionPriceRepository>();
        var categoryRepo = scope.ServiceProvider.GetRequiredService<IEditionCategoryRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IEntitlementsUnitOfWork>();
        var loggerFactory = scope.ServiceProvider.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger("EditionSeeder");

        // ── 1. Upsert Categories ──────────────────────────────────────────────
        var generalCategory = await UpsertCategoryAsync(
            categoryRepo,
            "general",
            "General",
            "عام",
            iconKey: "building-2",
            "General-purpose SaaS platform.",
            descriptionAr: "منصة SaaS متعددة الأغراض.",
            sortOrder: 1
        );
        var erpCategory = await UpsertCategoryAsync(
            categoryRepo,
            "erp",
            "ERP Suite",
            "مجموعة تخطيط الموارد",
            iconKey: "factory",
            "End-to-end ERP with finance, HR, and inventory.",
            descriptionAr: "نظام ERP متكامل مع التمويل والموارد البشرية والمخزون.",
            sortOrder: 2
        );
        var healthcareCategory = await UpsertCategoryAsync(
            categoryRepo,
            "healthcare",
            "Healthcare",
            "الرعاية الصحية",
            iconKey: "heart-pulse",
            "Clinical, compliance, and patient management.",
            descriptionAr: "إدارة عيادية ومتوافقة ورعاية المرضى.",
            sortOrder: 3
        );
        // Sports Operations OS — Venue (facility/booking), Academy (multi-sport athlete
        // development), and Football Intelligence. sortOrder 0 (leads the tab strip): the
        // flagship vertical per the current product blueprint, not an add-on to General.
        var sportsCategory = await UpsertCategoryAsync(
            categoryRepo,
            "sports",
            "Sports Operations",
            "عمليات الأندية الرياضية",
            iconKey: "trophy",
            "Facility booking, multi-sport academy operations, and football intelligence.",
            descriptionAr: "حجز المنشآت، وإدارة أكاديميات متعددة الرياضات، وذكاء كرة القدم.",
            sortOrder: 0
        );
        await unitOfWork.SaveChangesAsync();

        // ── 2. Retire legacy editions (Free / Standard / Enterprise) ─────────
        await RetireLegacyEditionsAsync(editionRepo, unitOfWork, logger);

        // ── 3. Load feature catalog ───────────────────────────────────────────
        var allFeatures = await featureRepo.GetAllAsync();
        var featureByName = allFeatures.Where(f => !f.IsDeleted).ToDictionary(f => f.Name, f => f);

        // ── 4. Upsert all 12 system editions ──────────────────────────────────
        int created = 0,
            updated = 0;

        // ── General Category ──
        var (gFree, c0) = await UpsertEditionAsync(
            editionRepo,
            unitOfWork,
            name: "general-free",
            displayNameEn: "Free",
            displayNameAr: "مجاني",
            tagline: "Get started for free",
            description: "Free plan with limited features. Perfect for evaluation.",
            tierLevel: 0,
            category: generalCategory,
            allowMonthly: false,
            allowYearly: false,
            allowLifetime: false,
            allowTrial: false,
            isSelfService: true,
            isContactSalesOnly: false,
            recommendationLabels: null,
            features: GetFreeFeatureValues(featureByName)
        );
        if (c0)
            created++;
        else
            updated++;

        var (gPro, c1) = await UpsertEditionAsync(
            editionRepo,
            unitOfWork,
            name: "general-pro",
            displayNameEn: "Pro",
            displayNameAr: "برو",
            tagline: "Scale your business",
            description: "Pro plan with generous quotas and most features enabled.",
            tierLevel: 1,
            category: generalCategory,
            allowMonthly: true,
            allowYearly: true,
            allowLifetime: false,
            allowTrial: true,
            isSelfService: true,
            isContactSalesOnly: false,
            recommendationLabels: "[\"Most Popular\"]",
            features: GetStandardFeatureValues(featureByName)
        );
        if (c1)
            created++;
        else
            updated++;

        var (gUltra, c2) = await UpsertEditionAsync(
            editionRepo,
            unitOfWork,
            name: "general-ultra",
            displayNameEn: "Ultra",
            displayNameAr: "الترا",
            tagline: "Unlimited power for enterprises",
            description: "Full-featured business plan with unlimited quotas, all modules, all security, and multi-level tenancy.",
            tierLevel: 2,
            category: generalCategory,
            allowMonthly: true,
            allowYearly: true,
            allowLifetime: true,
            allowTrial: false,
            isSelfService: true,
            isContactSalesOnly: false,
            recommendationLabels: "[\"Best Value\"]",
            features: GetEnterpriseFeatureValues(featureByName)
        );
        if (c2)
            created++;
        else
            updated++;

        var (gEnterprise, c3) = await UpsertEditionAsync(
            editionRepo,
            unitOfWork,
            name: "general-enterprise",
            displayNameEn: "Enterprise",
            displayNameAr: "المؤسسات المتميزة",
            tagline: "Custom solutions for large organisations",
            description: "Fully customised — contact sales for a tailored package.",
            tierLevel: 3,
            category: generalCategory,
            allowMonthly: false,
            allowYearly: false,
            allowLifetime: false,
            allowTrial: false,
            isSelfService: false,
            isContactSalesOnly: true,
            recommendationLabels: null,
            features: GetEnterpriseFeatureValues(featureByName)
        );
        if (c3)
            created++;
        else
            updated++;

        // ── ERP Category ──
        var (eFree, c4) = await UpsertEditionAsync(
            editionRepo,
            unitOfWork,
            name: "erp-free",
            displayNameEn: "ERP Free",
            displayNameAr: "ERP مجاني",
            tagline: "Start your ERP journey for free",
            description: "Free ERP plan with core inventory and HR. Ideal for evaluation.",
            tierLevel: 0,
            category: erpCategory,
            allowMonthly: false,
            allowYearly: false,
            allowLifetime: false,
            allowTrial: false,
            isSelfService: true,
            isContactSalesOnly: false,
            recommendationLabels: null,
            features: GetErpFreeFeatureValues(featureByName)
        );
        if (c4)
            created++;
        else
            updated++;

        var (ePro, c5) = await UpsertEditionAsync(
            editionRepo,
            unitOfWork,
            name: "erp-pro",
            displayNameEn: "ERP Pro",
            displayNameAr: "ERP برو",
            tagline: "Full ERP for growing businesses",
            description: "ERP Pro plan with finance, HR, inventory, and payroll.",
            tierLevel: 1,
            category: erpCategory,
            allowMonthly: true,
            allowYearly: true,
            allowLifetime: false,
            allowTrial: true,
            isSelfService: true,
            isContactSalesOnly: false,
            recommendationLabels: "[\"Most Popular\"]",
            features: GetErpStandardFeatureValues(featureByName)
        );
        if (c5)
            created++;
        else
            updated++;

        var (eUltra, c6) = await UpsertEditionAsync(
            editionRepo,
            unitOfWork,
            name: "erp-ultra",
            displayNameEn: "ERP Ultra",
            displayNameAr: "ERP الترا",
            tagline: "Business ERP with unlimited scale",
            description: "Full ERP suite — unlimited employees, unlimited payroll, advanced reporting.",
            tierLevel: 2,
            category: erpCategory,
            allowMonthly: true,
            allowYearly: true,
            allowLifetime: true,
            allowTrial: false,
            isSelfService: true,
            isContactSalesOnly: false,
            recommendationLabels: "[\"Best Value\"]",
            features: GetEnterpriseFeatureValues(featureByName)
        );
        if (c6)
            created++;
        else
            updated++;

        var (eEnterprise, c7) = await UpsertEditionAsync(
            editionRepo,
            unitOfWork,
            name: "erp-enterprise",
            displayNameEn: "ERP Enterprise",
            displayNameAr: "ERP المؤسسات المتميزة",
            tagline: "Custom ERP for enterprises",
            description: "Contact sales for a fully tailored ERP package.",
            tierLevel: 3,
            category: erpCategory,
            allowMonthly: false,
            allowYearly: false,
            allowLifetime: false,
            allowTrial: false,
            isSelfService: false,
            isContactSalesOnly: true,
            recommendationLabels: null,
            features: GetEnterpriseFeatureValues(featureByName)
        );
        if (c7)
            created++;
        else
            updated++;

        // ── Healthcare Category ──
        var (hFree, c8) = await UpsertEditionAsync(
            editionRepo,
            unitOfWork,
            name: "healthcare-free",
            displayNameEn: "Healthcare Free (Legacy/Deferred)",
            displayNameAr: "رعاية صحية مجانية (قديم/مؤجل)",
            tagline: "Start your healthcare journey for free",
            description: "Legacy Healthcare plan - preserved for migration compatibility.",
            tierLevel: 0,
            category: healthcareCategory,
            allowMonthly: false,
            allowYearly: false,
            allowLifetime: false,
            allowTrial: false,
            isSelfService: false,
            isContactSalesOnly: false,
            recommendationLabels: null,
            features: GetFreeFeatureValues(featureByName),
            isRetired: true
        );
        if (c8)
            created++;
        else
            updated++;

        var (hPro, c9) = await UpsertEditionAsync(
            editionRepo,
            unitOfWork,
            name: "healthcare-pro",
            displayNameEn: "Healthcare Pro (Legacy/Deferred)",
            displayNameAr: "رعاية صحية برو (قديم/مؤجل)",
            tagline: "Full-featured healthcare platform",
            description: "Legacy Healthcare plan - preserved for migration compatibility.",
            tierLevel: 1,
            category: healthcareCategory,
            allowMonthly: true,
            allowYearly: true,
            allowLifetime: false,
            allowTrial: true,
            isSelfService: false,
            isContactSalesOnly: false,
            recommendationLabels: null,
            features: GetStandardFeatureValues(featureByName),
            isRetired: true
        );
        if (c9)
            created++;
        else
            updated++;

        var (hUltra, c10) = await UpsertEditionAsync(
            editionRepo,
            unitOfWork,
            name: "healthcare-ultra",
            displayNameEn: "Healthcare Ultra (Legacy/Deferred)",
            displayNameAr: "رعاية صحية الترا (قديم/مؤجل)",
            tagline: "Business healthcare with unlimited scale",
            description: "Legacy Healthcare plan - preserved for migration compatibility.",
            tierLevel: 2,
            category: healthcareCategory,
            allowMonthly: true,
            allowYearly: true,
            allowLifetime: true,
            allowTrial: false,
            isSelfService: false,
            isContactSalesOnly: false,
            recommendationLabels: null,
            features: GetEnterpriseFeatureValues(featureByName),
            isRetired: true
        );
        if (c10)
            created++;
        else
            updated++;

        var (hEnterprise, c11) = await UpsertEditionAsync(
            editionRepo,
            unitOfWork,
            name: "healthcare-enterprise",
            displayNameEn: "Healthcare Enterprise (Legacy/Deferred)",
            displayNameAr: "رعاية صحية للمؤسسات المتميزة (قديم/مؤجل)",
            tagline: "Custom healthcare solutions",
            description: "Legacy Healthcare plan - preserved for migration compatibility.",
            tierLevel: 3,
            category: healthcareCategory,
            allowMonthly: false,
            allowYearly: false,
            allowLifetime: false,
            allowTrial: false,
            isSelfService: false,
            isContactSalesOnly: false,
            recommendationLabels: null,
            features: GetEnterpriseFeatureValues(featureByName),
            isRetired: true
        );
        if (c11)
            created++;
        else
            updated++;

        // ── Sports Category ──
        // Reuses the General tier feature builders as-is: Venue/Academy/FootballIntelligence
        // are already baked into GetStandardFeatureValues (Pro) and GetEnterpriseFeatureValues
        // (Ultra/Enterprise) — see the "Sports Operations Packs" block those builders share.
        // Sports gets its own category+editions so the buyer-facing plan picker, pricing, and
        // copy are sports-native instead of hiding behind the generic "General" label.
        var (sFree, c12) = await UpsertEditionAsync(
            editionRepo,
            unitOfWork,
            name: "sports-free",
            displayNameEn: "Free",
            displayNameAr: "مجاني",
            tagline: "Get your club online for free",
            description: "Free plan with limited features. Perfect for evaluating a single facility or squad.",
            tierLevel: 0,
            category: sportsCategory,
            allowMonthly: false,
            allowYearly: false,
            allowLifetime: false,
            allowTrial: false,
            isSelfService: true,
            isContactSalesOnly: false,
            recommendationLabels: null,
            features: GetFreeFeatureValues(featureByName)
        );
        if (c12)
            created++;
        else
            updated++;

        var (sPro, c13) = await UpsertEditionAsync(
            editionRepo,
            unitOfWork,
            name: "sports-pro",
            displayNameEn: "Pro",
            displayNameAr: "برو",
            tagline: "Run the club like the pros",
            description: "Facility booking and resource scheduling across your venues, with generous quotas.",
            tierLevel: 1,
            category: sportsCategory,
            allowMonthly: true,
            allowYearly: true,
            allowLifetime: false,
            allowTrial: true,
            isSelfService: true,
            isContactSalesOnly: false,
            recommendationLabels: "[\"Most Popular\"]",
            features: GetStandardFeatureValues(featureByName)
        );
        if (c13)
            created++;
        else
            updated++;

        var (sUltra, c14) = await UpsertEditionAsync(
            editionRepo,
            unitOfWork,
            name: "sports-ultra",
            displayNameEn: "Ultra",
            displayNameAr: "الترا",
            tagline: "Unlimited scale for multi-venue operators",
            description: "Unlimited facilities and bookable resources across every venue you operate.",
            tierLevel: 2,
            category: sportsCategory,
            allowMonthly: true,
            allowYearly: true,
            allowLifetime: true,
            allowTrial: false,
            isSelfService: true,
            isContactSalesOnly: false,
            recommendationLabels: "[\"Best Value\"]",
            features: GetEnterpriseFeatureValues(featureByName)
        );
        if (c14)
            created++;
        else
            updated++;

        var (sEnterprise, c15) = await UpsertEditionAsync(
            editionRepo,
            unitOfWork,
            name: "sports-enterprise",
            displayNameEn: "Enterprise",
            displayNameAr: "المؤسسات المتميزة",
            tagline: "Custom solutions for federations and multi-club groups",
            description: "Fully customised — contact sales for a tailored package.",
            tierLevel: 3,
            category: sportsCategory,
            allowMonthly: false,
            allowYearly: false,
            allowLifetime: false,
            allowTrial: false,
            isSelfService: false,
            isContactSalesOnly: true,
            recommendationLabels: null,
            features: GetEnterpriseFeatureValues(featureByName)
        );
        if (c15)
            created++;
        else
            updated++;

        // Batch SaveChangesAsync to save all 12 editions and 1300+ features in a single
        // roundtrip. This seeder is idempotent by design (upsert-by-stable-Name-key /
        // upsert-by-EditionId+FeatureId) and runs on every app boot (EntitlementsStartupSeeder
        // is an IHostedService — every `dotnet watch` restart re-runs it automatically), so
        // two instances starting at once -- two replicas, a redeploy overlapping the outgoing
        // instance's own boot seed, or a local watch restart overlapping a manual CLI reseed
        // -- legitimately race on the same rows. Both sides are converging on the identical
        // target values (BuildFeatures is a pure function of the same hardcoded catalog), so
        // on a concurrency conflict the correct move is reload-and-retry (EF's documented
        // pattern), not fail: the "conflict" is never a real edit being clobbered, only two
        // writers reaching the same answer at the same time.
        //
        // maxAttempts=3 was measured insufficient: a slower concurrent writer can still be
        // mid-batch on its OWN 1944-row pass, so each of our retries can land on a *different*
        // still-uncommitted row and burn through a low attempt budget without ever catching up.
        // A short backoff plus more headroom lets our retry land after the other writer's single
        // SaveChangesAsync call (it's one batch too, not a per-row race) has fully settled.
        const int maxAttempts = 8;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await unitOfWork.SaveChangesAsync();
                break;
            }
            catch (Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException ex) when (attempt < maxAttempts)
            {
                logger.LogWarning(
                    "EditionSeeder hit a concurrent-seed conflict on {Count} row(s) (attempt {Attempt}/{Max}) -- reloading and retrying",
                    ex.Entries.Count, attempt, maxAttempts);
                foreach (var entry in ex.Entries)
                {
                    // The other writer already committed this row (or removed it).
                    // Refresh from the database: if it still exists, EF resets this same
                    // tracked entry to Unchanged with the fresh DB values in place (no
                    // detach, so no risk of it being rediscovered as a new Add via the
                    // parent Edition's Features navigation on the next SaveChanges); if
                    // it's gone, EF detaches it and the retry simply omits that command.
                    await entry.ReloadAsync();
                }
                await Task.Delay(50 * attempt);
            }
        }

        // ── 5. Set FallbackEditionId (Pro/Ultra/Enterprise → Free within each category) ──
        await SetFallbackAsync(editionRepo, unitOfWork, gPro, gFree);
        await SetFallbackAsync(editionRepo, unitOfWork, gUltra, gFree);
        await SetFallbackAsync(editionRepo, unitOfWork, gEnterprise, gFree);
        await SetFallbackAsync(editionRepo, unitOfWork, ePro, eFree);
        await SetFallbackAsync(editionRepo, unitOfWork, eUltra, eFree);
        await SetFallbackAsync(editionRepo, unitOfWork, eEnterprise, eFree);
        await SetFallbackAsync(editionRepo, unitOfWork, hPro, hFree);
        await SetFallbackAsync(editionRepo, unitOfWork, hUltra, hFree);
        await SetFallbackAsync(editionRepo, unitOfWork, hEnterprise, hFree);
        await SetFallbackAsync(editionRepo, unitOfWork, sPro, sFree);
        await SetFallbackAsync(editionRepo, unitOfWork, sUltra, sFree);
        await SetFallbackAsync(editionRepo, unitOfWork, sEnterprise, sFree);

        // Batch SaveChangesAsync after setting all fallback IDs
        await unitOfWork.SaveChangesAsync();

        // ── 6. Upsert prices (Standard + Enterprise × 3 currencies × Monthly + Yearly) ──
        // Prices: keyed on (EditionId, Currency, BillingCycle) — upserted, not duplicated.
        // Free and Ultimate editions: no price rows (absence = free / contact-sales).
        // Enterprise gets Lifetime rows. Standard does NOT.

        var pricedEditions = new[]
        {
            // General
            (
                Edition: gPro,
                Monthly_USD: 49m,
                Yearly_USD: 490m,
                Lifetime_USD: (decimal?)null,
                Monthly_EUR: 45m,
                Yearly_EUR: 450m,
                Lifetime_EUR: (decimal?)null,
                Monthly_SAR: 184m,
                Yearly_SAR: 1840m,
                Lifetime_SAR: (decimal?)null,
                Monthly_EGP: 2490m,
                Yearly_EGP: 24900m,
                Lifetime_EGP: (decimal?)null
            ),
            (
                Edition: gUltra,
                Monthly_USD: 99m,
                Yearly_USD: 990m,
                Lifetime_USD: 1990m,
                Monthly_EUR: 89m,
                Yearly_EUR: 890m,
                Lifetime_EUR: 1790m,
                Monthly_SAR: 371m,
                Yearly_SAR: 3710m,
                Lifetime_SAR: 7460m,
                Monthly_EGP: 4990m,
                Yearly_EGP: 49900m,
                Lifetime_EGP: 99900m
            ),
            // ERP
            (
                Edition: ePro,
                Monthly_USD: 79m,
                Yearly_USD: 790m,
                Lifetime_USD: (decimal?)null,
                Monthly_EUR: 72m,
                Yearly_EUR: 720m,
                Lifetime_EUR: (decimal?)null,
                Monthly_SAR: 296m,
                Yearly_SAR: 2960m,
                Lifetime_SAR: (decimal?)null,
                Monthly_EGP: 3990m,
                Yearly_EGP: 39900m,
                Lifetime_EGP: (decimal?)null
            ),
            (
                Edition: eUltra,
                Monthly_USD: 149m,
                Yearly_USD: 1490m,
                Lifetime_USD: 2990m,
                Monthly_EUR: 135m,
                Yearly_EUR: 1350m,
                Lifetime_EUR: 2700m,
                Monthly_SAR: 559m,
                Yearly_SAR: 5590m,
                Lifetime_SAR: 11200m,
                Monthly_EGP: 7490m,
                Yearly_EGP: 74900m,
                Lifetime_EGP: 149900m
            ),
            // Healthcare
            (
                Edition: hPro,
                Monthly_USD: 89m,
                Yearly_USD: 890m,
                Lifetime_USD: (decimal?)null,
                Monthly_EUR: 81m,
                Yearly_EUR: 810m,
                Lifetime_EUR: (decimal?)null,
                Monthly_SAR: 334m,
                Yearly_SAR: 3340m,
                Lifetime_SAR: (decimal?)null,
                Monthly_EGP: 4490m,
                Yearly_EGP: 44900m,
                Lifetime_EGP: (decimal?)null
            ),
            (
                Edition: hUltra,
                Monthly_USD: 169m,
                Yearly_USD: 1690m,
                Lifetime_USD: 3390m,
                Monthly_EUR: 154m,
                Yearly_EUR: 1540m,
                Lifetime_EUR: 3080m,
                Monthly_SAR: 634m,
                Yearly_SAR: 6340m,
                Lifetime_SAR: 12700m,
                Monthly_EGP: 8490m,
                Yearly_EGP: 84900m,
                Lifetime_EGP: 169900m
            ),
            // Sports
            (
                Edition: sPro,
                Monthly_USD: 59m,
                Yearly_USD: 590m,
                Lifetime_USD: (decimal?)null,
                Monthly_EUR: 54m,
                Yearly_EUR: 540m,
                Lifetime_EUR: (decimal?)null,
                Monthly_SAR: 219m,
                Yearly_SAR: 2190m,
                Lifetime_SAR: (decimal?)null,
                Monthly_EGP: 2990m,
                Yearly_EGP: 29900m,
                Lifetime_EGP: (decimal?)null
            ),
            (
                Edition: sUltra,
                Monthly_USD: 119m,
                Yearly_USD: 1190m,
                Lifetime_USD: 2390m,
                Monthly_EUR: 109m,
                Yearly_EUR: 1090m,
                Lifetime_EUR: 2190m,
                Monthly_SAR: 446m,
                Yearly_SAR: 4460m,
                Lifetime_SAR: 8920m,
                Monthly_EGP: 5990m,
                Yearly_EGP: 59900m,
                Lifetime_EGP: 119900m
            ),
        };

        foreach (
            var (
                edition,
                mUSD,
                yUSD,
                lUSD,
                mEUR,
                yEUR,
                lEUR,
                mSAR,
                ySAR,
                lSAR,
                mEGP,
                yEGP,
                lEGP
            ) in pricedEditions
        )
        {
            await priceRepo.UpsertAsync(
                MakePrice(edition.Id, Currency.USD, BillingCycle.Monthly, mUSD)
            );
            await priceRepo.UpsertAsync(
                MakePrice(edition.Id, Currency.USD, BillingCycle.Yearly, yUSD)
            );
            await priceRepo.UpsertAsync(
                MakePrice(edition.Id, Currency.EUR, BillingCycle.Monthly, mEUR)
            );
            await priceRepo.UpsertAsync(
                MakePrice(edition.Id, Currency.EUR, BillingCycle.Yearly, yEUR)
            );
            await priceRepo.UpsertAsync(
                MakePrice(edition.Id, Currency.SAR, BillingCycle.Monthly, mSAR)
            );
            await priceRepo.UpsertAsync(
                MakePrice(edition.Id, Currency.SAR, BillingCycle.Yearly, ySAR)
            );
            await priceRepo.UpsertAsync(
                MakePrice(edition.Id, Currency.EGP, BillingCycle.Monthly, mEGP)
            );
            await priceRepo.UpsertAsync(
                MakePrice(edition.Id, Currency.EGP, BillingCycle.Yearly, yEGP)
            );
            if (lUSD.HasValue)
                await priceRepo.UpsertAsync(
                    MakePrice(edition.Id, Currency.USD, BillingCycle.Lifetime, lUSD.Value)
                );
            if (lEUR.HasValue)
                await priceRepo.UpsertAsync(
                    MakePrice(edition.Id, Currency.EUR, BillingCycle.Lifetime, lEUR.Value)
                );
            if (lSAR.HasValue)
                await priceRepo.UpsertAsync(
                    MakePrice(edition.Id, Currency.SAR, BillingCycle.Lifetime, lSAR.Value)
                );
            if (lEGP.HasValue)
                await priceRepo.UpsertAsync(
                    MakePrice(edition.Id, Currency.EGP, BillingCycle.Lifetime, lEGP.Value)
                );
        }

        await unitOfWork.SaveChangesAsync();

        logger.LogInformation(
            "EditionSeeder: complete — {Created} created, {Updated} updated (16 editions across 4 categories). "
                + "General: Free/Pro/Ultra/Enterprise; ERP: Free/Pro/Ultra/Enterprise; Healthcare: Free/Pro/Ultra/Enterprise; "
                + "Sports: Free/Pro/Ultra/Enterprise. "
                + "Prices seeded: USD, EUR, SAR, EGP (strategic hand-set).",
            created,
            updated
        );
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static async Task<EditionCategory> UpsertCategoryAsync(
        IEditionCategoryRepository repo,
        string name,
        string displayNameEn,
        string displayNameAr,
        string iconKey,
        string description,
        string? descriptionAr,
        int sortOrder
    )
    {
        var existing = await repo.GetByNameAsync(name);
        if (existing is not null)
        {
            // Update all mutable fields in case of text/icon change
            existing.DisplayNameEn = displayNameEn;
            existing.DisplayNameAr = displayNameAr;
            existing.Description = description;
            existing.DescriptionAr = descriptionAr;
            existing.IconKey = iconKey;
            existing.SortOrder = sortOrder;
            existing.IsSystem = true;
            repo.Update(existing);
            return existing;
        }

        var category = new EditionCategory
        {
            Id = Guid.NewGuid(),
            Name = name,
            DisplayNameEn = displayNameEn,
            DisplayNameAr = displayNameAr,
            Description = description,
            DescriptionAr = descriptionAr,
            IconKey = iconKey,
            SortOrder = sortOrder,
            IsSystem = true,
            IsActive = true,
        };
        await repo.AddAsync(category);
        return category;
    }

    private static async Task RetireLegacyEditionsAsync(
        IEditionRepository repo,
        IEntitlementsUnitOfWork unitOfWork,
        ILogger logger
    )
    {
        // Legacy keys: pre-redesign editions with single-word names
        string[] legacyNames = ["Free", "Standard", "Enterprise"];
        foreach (var name in legacyNames)
        {
            // Use tracked FindAsync by exact name to avoid untracked entity graph mapping issues
            var items = await repo.FindAsync(e => e.Name == name && e.IsSystem && !e.IsRetired);
            foreach (var edition in items)
            {
                edition.IsRetired = true;
                edition.IsSelfServiceEnabled = false;
                repo.Update(edition);
                logger.LogInformation(
                    "EditionSeeder: Retired legacy edition '{Name}' (Id={Id})",
                    name,
                    edition.Id
                );
            }
        }
        await unitOfWork.SaveChangesAsync();
    }

    private static async Task<(Edition Edition, bool WasCreated)> UpsertEditionAsync(
        IEditionRepository repo,
        IEntitlementsUnitOfWork unitOfWork,
        string name,
        string displayNameEn,
        string displayNameAr,
        string tagline,
        string description,
        int tierLevel,
        EditionCategory category,
        bool allowMonthly,
        bool allowYearly,
        bool allowLifetime,
        bool allowTrial,
        bool isSelfService,
        bool isContactSalesOnly,
        string? recommendationLabels,
        List<EditionFeature> features,
        bool isRetired = false
    )
    {
        // Use tracked FindAsync by exact name so EF Core tracks the returned instance,
        // preventing tracking conflict exceptions when navigation properties like FallbackEdition are updated.
        var items = await repo.FindAsync(e => e.Name == name && e.IsSystem);
        var existing = items.FirstOrDefault();

        if (existing is not null)
        {
            // Update mutable fields (never change the Name key or Id)
            existing.DisplayNameEn = displayNameEn;
            existing.DisplayNameAr = displayNameAr;
            existing.Tagline = tagline;
            existing.Description = description;
            existing.TierLevel = tierLevel;
            existing.AllowMonthly = allowMonthly;
            existing.AllowYearly = allowYearly;
            existing.AllowLifetime = allowLifetime;
            existing.AllowTrial = allowTrial;
            existing.TrialDurationDays = allowTrial ? 14 : 0;
            existing.IsSelfServiceEnabled = isSelfService;
            existing.IsContactSalesOnly = isContactSalesOnly;
            existing.IsRetired = isRetired; // Apply the retired state
            existing.RecommendationLabels = recommendationLabels;
            existing.EditionCategoryId = category.Id;
            repo.Update(existing);

            // Sync Features: without this, an edition that already exists never receives
            // Feature/quota keys registered after it was first seeded (e.g. a module whose
            // IModuleFeatureProvider was only just wired into DI) -- the `features` list
            // built by BuildFeatures(...) above was previously discarded entirely on this
            // branch. Reload a tracked copy with Features eager-loaded: the plain
            // FindAsync(...) used to obtain `existing` does not include the collection
            // (no lazy-loading proxies are configured), so `existing.Features` cannot be
            // trusted for this comparison. Only adds rows missing a FeatureId or refreshes
            // values on rows that already exist -- never removes a row, so a manually
            // removed admin override is never silently resurrected or destroyed by a
            // routine reseed.
            var tracked = await repo.GetWithFeaturesTrackedAsync(existing.Id) ?? existing;
            var existingFeaturesByFeatureId = tracked.Features
                .Where(ef => !ef.IsDeleted)
                .ToDictionary(ef => ef.FeatureId);

            foreach (var feature in features)
            {
                if (existingFeaturesByFeatureId.TryGetValue(feature.FeatureId, out var existingFeature))
                {
                    existingFeature.Value = feature.Value;
                    existingFeature.DisplayLabelEn = feature.DisplayLabelEn;
                    existingFeature.DisplayLabelAr = feature.DisplayLabelAr;
                    existingFeature.IsHighlight = feature.IsHighlight;
                    existingFeature.HighlightOrder = feature.HighlightOrder;
                }
                else
                {
                    feature.EditionId = tracked.Id;
                    tracked.Features.Add(feature);
                }
            }

            return (existing, false);
        }

        // Create new edition
        var id = Guid.NewGuid();
        foreach (var f in features)
            f.EditionId = id;

        var edition = new Edition
        {
            Id = id,
            Name = name,
            DisplayNameEn = displayNameEn,
            DisplayNameAr = displayNameAr,
            Tagline = tagline,
            Description = description,
            TierLevel = tierLevel,
            AllowMonthly = allowMonthly,
            AllowYearly = allowYearly,
            AllowLifetime = allowLifetime,
            AllowTrial = allowTrial,
            TrialDurationDays = allowTrial ? 14 : 0,
            TrialIsFree = true,
            TrialDiscountPercent = 100,
            IsSystem = true,
            IsRetired = isRetired,
            IsSelfServiceEnabled = isSelfService,
            IsContactSalesOnly = isContactSalesOnly,
            RecommendationLabels = recommendationLabels,
            EditionCategoryId = category.Id,
            Features = features,
        };
        await repo.AddAsync(edition);
        // SaveChangesAsync is deferred to the batch level in SeedAsync to avoid sequential network roundtrips
        return (edition, true);
    }

    private static async Task SetFallbackAsync(
        IEditionRepository repo,
        IEntitlementsUnitOfWork unitOfWork,
        Edition edition,
        Edition fallback
    )
    {
        if (edition.FallbackEditionId == fallback.Id)
            return; // Already set
        edition.FallbackEditionId = fallback.Id;
        repo.Update(edition);
        // SaveChangesAsync is deferred to the batch level in SeedAsync
    }

    private static EditionPrice MakePrice(
        Guid editionId,
        Currency currency,
        BillingCycle cycle,
        decimal amount
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            EditionId = editionId,
            Currency = currency,
            BillingCycle = cycle,
            Amount = amount,
        };

    // ── ERP-specific feature overrides ────────────────────────────────────────
    //
    // ERP editions currently reuse the General tier feature sets.
    // When real ERP modules are implemented, add module-specific overrides here.

    public static List<EditionFeature> GetErpFreeFeatureValues(Dictionary<string, Feature> features)
    {
        var values = GetFreeFeatureOverrides();
        return BuildFeatures(features, values);
    }

    public static List<EditionFeature> GetErpStandardFeatureValues(
        Dictionary<string, Feature> features
    )
    {
        var values = GetStandardFeatureOverrides();
        var labels = GetStandardDisplayLabels();
        var highlights = GetStandardHighlights();
        return BuildFeatures(features, values, labels, highlights);
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  FREE TIER  —  Limited modules, low quotas, no advanced security
    // ═══════════════════════════════════════════════════════════════════════

    public static List<EditionFeature> GetFreeFeatureValues(Dictionary<string, Feature> features)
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
            ["Integrations.Access"] = "false",
            ["Integrations.Enabled"] = "false",
            ["Integrations.Webhooks.Enabled"] = "false",
            ["Integrations.Webhooks.MaxPerTenant"] = "0",
            ["Integrations.ApiKeys.Enabled"] = "false",
            ["Integrations.ApiKeys.MaxPerTenant"] = "0",
            ["Hrms.Staff.MaxPerTenant"] = "0",
            ["OrganizationCore.Branches.MaxPerTenant"] = "0",
            ["OrganizationCore.Departments.MaxPerTenant"] = "0",
            ["OrganizationCore.Teams.MaxPerTenant"] = "0",
            ["PartyKernel.Parties.MaxPerTenant"] = "0",
            ["CustomFields.Fields.MaxPerTenant"] = "0",
            ["WorkManagement.Tasks.MaxPerTenant"] = "0",
            ["Analytics.Dashboards.MaxPerTenant"] = "0",

            // ── Sports Operations Packs (all off for free) ──
            ["Venue.Enabled"] = "false",
            ["Venue.MaxFacilities"] = "0",
            ["Venue.MaxBookableResources"] = "0",
            ["Venue.MaxReservationsPerMonth"] = "0",
            ["Academy.Enabled"] = "false",
            ["Academy.MaxAthletes"] = "0",
            ["Academy.MaxPrograms"] = "0",
            ["Academy.MaxTrainingGroups"] = "0",
            ["FootballIntelligence.Enabled"] = "false",
            ["FootballIntelligence.MaxEvaluationTemplates"] = "0",
            ["FootballIntelligence.MaxActivePositionTrials"] = "0",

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
            // F-09: deferred quota keys — literal 0 (not a real limit) while Plugins.Enabled is false.
            ["Plugins.MaxApiCallsPerMinute"] = "0",
            ["Plugins.DataStoreSizeBytes"] = "0",

            // ── Marketplace (all off for free) ──
            ["Marketplace.Enabled"] = "false",
            ["Marketplace.SubmitApps"] = "false",
            ["Marketplace.Monetization"] = "false",
            ["Marketplace.MaxListings"] = "0",
            ["Marketplace.CommissionRatePercent"] = "-1",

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

            // Explicit disabled values prevent provider additions from silently inheriting defaults.
            ["Hrms.Access"] = "false",
            ["Hrms.Enabled"] = "false",
            ["OrganizationCore.Access"] = "false",
            ["OrganizationCore.Enabled"] = "false",
            ["PartyKernel.Access"] = "false",
            ["PartyKernel.Enabled"] = "false",
            ["CustomFields.Access"] = "false",
            ["CustomFields.Enabled"] = "false",
            ["WorkManagement.Access"] = "false",
            ["WorkManagement.Enabled"] = "false",
            ["Analytics.Access"] = "false",
            ["Analytics.Enabled"] = "false",
            ["Compliance.AuditTrail.Enabled"] = "false",
            ["Compliance.DataRetention.Enabled"] = "false",
            ["Compliance.DataSubjectRequests.Enabled"] = "false",
            ["Entitlements.Bundles.Enabled"] = "false",
            ["Entitlements.OnboardingEngine.Enabled"] = "false",
            ["Marketplace.Reviews"] = "false",
        };

        var labels = new Dictionary<string, (string En, string Ar)>
        {
            ["Identity.Admins.MaxPerTenant"] = ("Up to 2 Admins", "حتى 2 مسؤولين"),
            ["Identity.Users.MaxPerTenant"] = ("Up to 5 Users", "حتى 5 مستخدمين"),
            ["Identity.Roles.MaxPerTenant"] = ("Up to 2 Roles", "حتى 2 أدوار"),
        };

        // Curated highlights for the Free plan card (what customers see first)
        var highlights = new Dictionary<string, int>
        {
            ["Identity.Admins.MaxPerTenant"] = 1,
            ["Identity.Users.MaxPerTenant"] = 2,
            ["Identity.Roles.MaxPerTenant"] = 3,
        };

        return BuildFeatures(features, values, labels, highlights);
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  STANDARD TIER  —  Most modules enabled, moderate quotas, core security
    // ═══════════════════════════════════════════════════════════════════════

    public static List<EditionFeature> GetStandardFeatureValues(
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
            ["Integrations.Access"] = "true",
            ["Integrations.Enabled"] = "true",
            ["Integrations.Webhooks.Enabled"] = "true",
            ["Integrations.Webhooks.MaxPerTenant"] = "10",
            ["Integrations.ApiKeys.Enabled"] = "true",
            ["Integrations.ApiKeys.MaxPerTenant"] = "10",
            ["Hrms.Staff.MaxPerTenant"] = "50",
            ["OrganizationCore.Branches.MaxPerTenant"] = "5",
            ["OrganizationCore.Departments.MaxPerTenant"] = "10",
            ["OrganizationCore.Teams.MaxPerTenant"] = "20",
            ["PartyKernel.Parties.MaxPerTenant"] = "500",
            ["CustomFields.Fields.MaxPerTenant"] = "10",
            ["WorkManagement.Tasks.MaxPerTenant"] = "200",
            ["Analytics.Dashboards.MaxPerTenant"] = "5",

            // ── Sports Operations Packs (Standard tier) ──
            ["Venue.Enabled"] = "true",
            ["Venue.MaxFacilities"] = "2",
            ["Venue.MaxBookableResources"] = "10",
            ["Venue.MaxReservationsPerMonth"] = "500",
            // Academy and FootballIntelligence are NOT shipped modules (no directory under
            // src/Modules). They stay disabled until those modules exist, so no plan sells
            // what the product cannot deliver. Re-enable together with the module. See VEN-03.
            ["Academy.Enabled"] = "false",
            ["Academy.MaxAthletes"] = "0",
            ["Academy.MaxPrograms"] = "0",
            ["Academy.MaxTrainingGroups"] = "0",
            ["FootballIntelligence.Enabled"] = "false",
            ["FootballIntelligence.MaxEvaluationTemplates"] = "0",
            ["FootballIntelligence.MaxActivePositionTrials"] = "0",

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
            // F-09: deferred quota keys — literal 0 (not a real limit); Plugins remains business-deferred.
            ["Plugins.MaxApiCallsPerMinute"] = "0",
            ["Plugins.DataStoreSizeBytes"] = "0",

            // ── Marketplace (off for Standard — vendors must be Enterprise) ──
            ["Marketplace.Enabled"] = "false",
            ["Marketplace.SubmitApps"] = "false",
            ["Marketplace.Monetization"] = "false",
            ["Marketplace.MaxListings"] = "0",
            ["Marketplace.CommissionRatePercent"] = "-1",

            // ── Compliance (Legally required — enabled for all tiers) ──
            ["Compliance.Enabled"] = "true",
            ["Compliance.ConsentManagement.Enabled"] = "true",
            ["Compliance.Dsr.Enabled"] = "true",
            ["Compliance.Dsr.MaxActivePerTenant"] = "-1",
            ["Compliance.Dsr.SlaHours"] = "168", // 7-day SLA for Standard
            ["Compliance.Retention.Enabled"] = "true",
            ["Compliance.DataInventory.Enabled"] = "true",
            ["Compliance.Reports.Enabled"] = "true",
            ["Compliance.Reports.MaxPerMonth"] = "-1",
            ["Compliance.Regulations.MaxPerTenant"] = "-1",
            ["Compliance.AutoDsrExecution.Enabled"] = "true",
            ["Compliance.ConsentExpiry.Enabled"] = "true",

            // Explicit values for the horizontal foundation modules.
            ["Hrms.Access"] = "true",
            ["Hrms.Enabled"] = "true",
            ["OrganizationCore.Access"] = "true",
            ["OrganizationCore.Enabled"] = "true",
            ["PartyKernel.Access"] = "true",
            ["PartyKernel.Enabled"] = "true",
            ["CustomFields.Access"] = "true",
            ["CustomFields.Enabled"] = "true",
            ["WorkManagement.Access"] = "true",
            ["WorkManagement.Enabled"] = "true",
            ["Analytics.Access"] = "true",
            ["Analytics.Enabled"] = "true",
            ["Compliance.AuditTrail.Enabled"] = "true",
            ["Compliance.DataRetention.Enabled"] = "true",
            ["Compliance.DataSubjectRequests.Enabled"] = "true",
            ["Entitlements.Bundles.Enabled"] = "false",
            ["Entitlements.OnboardingEngine.Enabled"] = "true",
            ["Marketplace.Reviews"] = "false",
        };

        var labels = new Dictionary<string, (string En, string Ar)>
        {
            ["Identity.Admins.MaxPerTenant"] = ("Up to 25 Admins", "حتى 25 مسؤولاً"),
            ["Identity.Users.MaxPerTenant"] = ("Up to 100 Users", "حتى 100 مستخدم"),
            ["Identity.Roles.MaxPerTenant"] = ("Up to 10 Roles", "حتى 10 أدوار"),
        };

        // Curated highlights for the Standard plan card
        var highlights = new Dictionary<string, int>
        {
            ["Identity.Admins.MaxPerTenant"] = 1,
            ["Identity.Users.MaxPerTenant"] = 2,
            ["Identity.Roles.MaxPerTenant"] = 3,
        };

        return BuildFeatures(features, values, labels, highlights);
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  ENTERPRISE TIER  —  Everything enabled, unlimited quotas, all security
    // ═══════════════════════════════════════════════════════════════════════

    public static List<EditionFeature> GetEnterpriseFeatureValues(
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
            ["Integrations.Webhooks.Enabled"] = "true",
            ["Integrations.Webhooks.MaxPerTenant"] = "-1",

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
            // F-09: deferred quota keys — literal 0 (not a real limit); Plugins/Marketplace remain business-deferred.
            ["Plugins.MaxApiCallsPerMinute"] = "0",
            ["Plugins.DataStoreSizeBytes"] = "0",

            // ── Marketplace (fully unlocked — Enterprise can be vendors) ──
            ["Marketplace.Enabled"] = "true",
            ["Marketplace.SubmitApps"] = "true",
            ["Marketplace.Monetization"] = "true",
            ["Marketplace.MaxListings"] = "-1",
            // Enterprise is currently the only tier that can vendor on the marketplace at
            // all (SubmitApps is false everywhere else) -- give the one tier that can
            // actually sell the best rate, matching the "-1 unlimited" treatment everything
            // else gets at this tier. 0 = platform takes no cut from Enterprise vendors.
            ["Marketplace.CommissionRatePercent"] = "0",

            ["Integrations.Access"] = "true",
            ["Integrations.Enabled"] = "true",
            ["Integrations.ApiKeys.Enabled"] = "true",
            ["Integrations.ApiKeys.MaxPerTenant"] = "-1",
            ["Hrms.Access"] = "true",
            ["Hrms.Enabled"] = "true",
            ["WorkManagement.Access"] = "true",
            ["WorkManagement.Enabled"] = "true",
            ["CustomFields.Access"] = "true",
            ["CustomFields.Enabled"] = "true",
            ["OrganizationCore.Access"] = "true",
            ["OrganizationCore.Enabled"] = "true",
            ["PartyKernel.Access"] = "true",
            ["PartyKernel.Enabled"] = "true",
            ["Analytics.Access"] = "true",
            ["Analytics.Enabled"] = "true",
            ["Hrms.Staff.MaxPerTenant"] = "-1",
            ["OrganizationCore.Branches.MaxPerTenant"] = "-1",
            ["OrganizationCore.Departments.MaxPerTenant"] = "-1",
            ["OrganizationCore.Teams.MaxPerTenant"] = "-1",
            ["PartyKernel.Parties.MaxPerTenant"] = "-1",
            ["CustomFields.Fields.MaxPerTenant"] = "-1",
            ["WorkManagement.Tasks.MaxPerTenant"] = "-1",
            ["Analytics.Dashboards.MaxPerTenant"] = "-1",

            // ── Sports Operations Packs (Enterprise tier) ──
            ["Venue.Enabled"] = "true",
            ["Venue.MaxFacilities"] = "-1",
            ["Venue.MaxBookableResources"] = "-1",
            ["Venue.MaxReservationsPerMonth"] = "-1",
            // Academy and FootballIntelligence are NOT shipped modules (no directory under
            // src/Modules). They stay disabled until those modules exist, so no plan sells
            // what the product cannot deliver. Re-enable together with the module. See VEN-03.
            ["Academy.Enabled"] = "false",
            ["Academy.MaxAthletes"] = "0",
            ["Academy.MaxPrograms"] = "0",
            ["Academy.MaxTrainingGroups"] = "0",
            ["FootballIntelligence.Enabled"] = "false",
            ["FootballIntelligence.MaxEvaluationTemplates"] = "0",
            ["FootballIntelligence.MaxActivePositionTrials"] = "0",

            // ── Compliance (Legally required — enabled for all tiers) ──
            ["Compliance.Enabled"] = "true",
            ["Compliance.ConsentManagement.Enabled"] = "true",
            ["Compliance.Dsr.Enabled"] = "true",
            ["Compliance.Dsr.MaxActivePerTenant"] = "-1",
            ["Compliance.Dsr.SlaHours"] = "72", // 3-day SLA for Enterprise
            ["Compliance.Retention.Enabled"] = "true",
            ["Compliance.DataInventory.Enabled"] = "true",
            ["Compliance.Reports.Enabled"] = "true",
            ["Compliance.Reports.MaxPerMonth"] = "-1",
            ["Compliance.Regulations.MaxPerTenant"] = "-1",
            ["Compliance.AutoDsrExecution.Enabled"] = "true",
            ["Compliance.ConsentExpiry.Enabled"] = "true",
            ["Compliance.AuditTrail.Enabled"] = "true",
            ["Compliance.DataRetention.Enabled"] = "true",
            ["Compliance.DataSubjectRequests.Enabled"] = "true",

            // ── Entitlements & Marketplace Additions ──
            ["Entitlements.Bundles.Enabled"] = "true",
            ["Entitlements.OnboardingEngine.Enabled"] = "true",
            ["Marketplace.Reviews"] = "true",
        };

        var labels = new Dictionary<string, (string En, string Ar)>
        {
            ["Identity.Admins.MaxPerTenant"] = ("Unlimited Admins", "مسؤولون بلا حدود"),
            ["Identity.Users.MaxPerTenant"] = ("Unlimited Users", "مستخدمون بلا حدود"),
            ["Identity.Roles.MaxPerTenant"] = ("Unlimited Roles", "أدوار بلا حدود"),
        };

        // Curated highlights for the Enterprise plan card
        var highlights = new Dictionary<string, int>
        {
            ["Identity.Admins.MaxPerTenant"] = 1,
            ["Identity.Users.MaxPerTenant"] = 2,
            ["Identity.Roles.MaxPerTenant"] = 3,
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
            ["Integrations.Webhooks.Enabled"] = "false",
            ["Integrations.Webhooks.MaxPerTenant"] = "0",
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
            ["Plugins.MaxApiCallsPerMinute"] = "0",
            ["Plugins.DataStoreSizeBytes"] = "0",
            ["Marketplace.Enabled"] = "false",
            ["Marketplace.SubmitApps"] = "false",
            ["Marketplace.Monetization"] = "false",
            ["Marketplace.MaxListings"] = "0",
            ["Marketplace.CommissionRatePercent"] = "-1",
            ["Integrations.Access"] = "false",
            ["Integrations.Enabled"] = "false",
            ["Hrms.Access"] = "false",
            ["Hrms.Enabled"] = "false",
            ["WorkManagement.Access"] = "false",
            ["WorkManagement.Enabled"] = "false",
            ["CustomFields.Access"] = "false",
            ["CustomFields.Enabled"] = "false",
            ["OrganizationCore.Access"] = "false",
            ["OrganizationCore.Enabled"] = "false",
            ["PartyKernel.Access"] = "false",
            ["PartyKernel.Enabled"] = "false",
            ["Analytics.Access"] = "false",
            ["Analytics.Enabled"] = "false",
            ["Integrations.ApiKeys.MaxPerTenant"] = "0",
            ["Integrations.ApiKeys.Enabled"] = "false",
            ["Hrms.Staff.MaxPerTenant"] = "0",
            ["OrganizationCore.Branches.MaxPerTenant"] = "0",
            ["OrganizationCore.Departments.MaxPerTenant"] = "0",
            ["OrganizationCore.Teams.MaxPerTenant"] = "0",
            ["PartyKernel.Parties.MaxPerTenant"] = "0",
            ["CustomFields.Fields.MaxPerTenant"] = "0",
            ["WorkManagement.Tasks.MaxPerTenant"] = "0",
            ["Analytics.Dashboards.MaxPerTenant"] = "0",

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
            ["Compliance.AuditTrail.Enabled"] = "false",
            ["Compliance.DataRetention.Enabled"] = "false",
            ["Compliance.DataSubjectRequests.Enabled"] = "false",
            ["Entitlements.Bundles.Enabled"] = "false",
            ["Entitlements.OnboardingEngine.Enabled"] = "false",
            ["Marketplace.Reviews"] = "false",
            // Sports Operations packs are intentionally unavailable in the ERP category.
            ["Venue.Enabled"] = "false",
            ["Venue.MaxFacilities"] = "0",
            ["Venue.MaxBookableResources"] = "0",
            ["Venue.MaxReservationsPerMonth"] = "0",
            ["Academy.Enabled"] = "false",
            ["Academy.MaxAthletes"] = "0",
            ["Academy.MaxPrograms"] = "0",
            ["Academy.MaxTrainingGroups"] = "0",
            ["FootballIntelligence.Enabled"] = "false",
            ["FootballIntelligence.MaxEvaluationTemplates"] = "0",
            ["FootballIntelligence.MaxActivePositionTrials"] = "0",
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
            ["Integrations.Webhooks.Enabled"] = "true",
            ["Integrations.Webhooks.MaxPerTenant"] = "5",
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
            ["Plugins.MaxApiCallsPerMinute"] = "0",
            ["Plugins.DataStoreSizeBytes"] = "0",
            ["Marketplace.Enabled"] = "true",
            ["Marketplace.SubmitApps"] = "false",
            ["Marketplace.Monetization"] = "false",
            ["Marketplace.MaxListings"] = "0",
            ["Marketplace.CommissionRatePercent"] = "-1",
            ["Integrations.Access"] = "true",
            ["Integrations.Enabled"] = "true",
            ["Hrms.Access"] = "true",
            ["Hrms.Enabled"] = "true",
            ["WorkManagement.Access"] = "true",
            ["WorkManagement.Enabled"] = "true",
            ["CustomFields.Access"] = "true",
            ["CustomFields.Enabled"] = "true",
            ["OrganizationCore.Access"] = "true",
            ["OrganizationCore.Enabled"] = "true",
            ["PartyKernel.Access"] = "true",
            ["PartyKernel.Enabled"] = "true",
            ["Analytics.Access"] = "true",
            ["Analytics.Enabled"] = "true",
            ["Integrations.ApiKeys.MaxPerTenant"] = "5",
            ["Integrations.ApiKeys.Enabled"] = "true",
            ["Hrms.Staff.MaxPerTenant"] = "25",
            ["OrganizationCore.Branches.MaxPerTenant"] = "3",
            ["OrganizationCore.Departments.MaxPerTenant"] = "10",
            ["OrganizationCore.Teams.MaxPerTenant"] = "10",
            ["PartyKernel.Parties.MaxPerTenant"] = "100",
            ["CustomFields.Fields.MaxPerTenant"] = "5",
            ["WorkManagement.Tasks.MaxPerTenant"] = "100",
            ["Analytics.Dashboards.MaxPerTenant"] = "5",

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
            ["Compliance.AuditTrail.Enabled"] = "true",
            ["Compliance.DataRetention.Enabled"] = "true",
            ["Compliance.DataSubjectRequests.Enabled"] = "true",
            ["Entitlements.Bundles.Enabled"] = "false",
            ["Entitlements.OnboardingEngine.Enabled"] = "true",
            ["Marketplace.Reviews"] = "true",
            // Sports Operations packs are intentionally unavailable in the ERP category.
            ["Venue.Enabled"] = "false",
            ["Venue.MaxFacilities"] = "0",
            ["Venue.MaxBookableResources"] = "0",
            ["Venue.MaxReservationsPerMonth"] = "0",
            ["Academy.Enabled"] = "false",
            ["Academy.MaxAthletes"] = "0",
            ["Academy.MaxPrograms"] = "0",
            ["Academy.MaxTrainingGroups"] = "0",
            ["FootballIntelligence.Enabled"] = "false",
            ["FootballIntelligence.MaxEvaluationTemplates"] = "0",
            ["FootballIntelligence.MaxActivePositionTrials"] = "0",
        };
    }

    /// <summary>Returns the Standard tier display labels dictionary (mutable copy).</summary>
    private static Dictionary<string, (string En, string Ar)> GetStandardDisplayLabels() =>
        new()
        {
            ["Identity.Admins.MaxPerTenant"] = ("Up to 25 Admins", "حتى 25 مسؤولاً"),
            ["Identity.Users.MaxPerTenant"] = ("Up to 100 Users", "حتى 100 مستخدم"),
            ["Identity.Roles.MaxPerTenant"] = ("Up to 10 Roles", "حتى 10 أدوار"),
        };

    /// <summary>Returns the Standard tier highlights dictionary (mutable copy).</summary>
    private static Dictionary<string, int> GetStandardHighlights() =>
        new()
        {
            ["Identity.Admins.MaxPerTenant"] = 1,
            ["Identity.Users.MaxPerTenant"] = 2,
            ["Identity.Roles.MaxPerTenant"] = 3,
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
