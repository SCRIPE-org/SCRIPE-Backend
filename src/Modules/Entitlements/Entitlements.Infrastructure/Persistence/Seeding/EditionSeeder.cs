// FILE-EXCEPTION: file length

using Core.Domain.Enums;
using Core.Domain.ReferenceData;
using Entitlements.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Enums;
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
    public static Task SeedAsync(IServiceProvider serviceProvider) =>
        SeedAsync(serviceProvider, pruneOrphans: false, CancellationToken.None);

    public static async Task SeedAsync(
        IServiceProvider serviceProvider,
        bool pruneOrphans,
        CancellationToken ct = default
    )
    {
        using var scope = serviceProvider.CreateScope();
        var editionRepo = scope.ServiceProvider.GetRequiredService<IEditionRepository>();
        var featureRepo = scope.ServiceProvider.GetRequiredService<IFeatureRepository>();
        var priceRepo = scope.ServiceProvider.GetRequiredService<IEditionPriceRepository>();
        var categoryRepo = scope.ServiceProvider.GetRequiredService<IEditionCategoryRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IEntitlementsUnitOfWork>();
        var loggerFactory = scope.ServiceProvider.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger("EditionSeeder");

        // ── 1. Upsert Categories (Sports Operations & Neutral General Enterprise) ──
        var sportsCategory = await UpsertCategoryAsync(
            categoryRepo,
            "sports",
            "Sports & Venue Operations",
            "عمليات الأندية والمنشآت الرياضية",
            iconKey: "trophy",
            "Facility booking, resource scheduling, multi-sport academy, and venue operations.",
            descriptionAr: "حجز المنشآت، جدولة الموارد، الأكاديميات الرياضية، وعمليات الأندية والملاعب.",
            sortOrder: 0
        );
        var generalCategory = await UpsertCategoryAsync(
            categoryRepo,
            "general",
            "General Business",
            "الأعمال العامة والمؤسسات",
            iconKey: "briefcase",
            "Modular enterprise operations, CRM, HR, compliance, and commercial finance without sports dependencies.",
            descriptionAr: "إدارة المؤسسات، علاقات العملاء، الموارد البشرية، الامتثال، والفوترة التجارية المعيارية.",
            sortOrder: 1
        );
        await unitOfWork.SaveChangesAsync();

        // ── 2. Load feature catalog ───────────────────────────────────────────
        var allFeatures = await featureRepo.GetAllAsync();
        var featureByName = allFeatures.Where(f => !f.IsDeleted).ToDictionary(f => f.Name, f => f);

        // ── 3. Upsert exactly 4 Sports & Venue editions ───────────────────────
        int created = 0,
            updated = 0;

        var (sStarter, c0) = await UpsertEditionAsync(
            editionRepo,
            unitOfWork,
            name: "sports-starter",
            displayNameEn: "Club Starter",
            displayNameAr: "نادي أساسي",
            tagline: "Get your sports club or facility online for free",
            description: "Free starter plan for a single facility. Evaluate booking and schedule management.",
            tierLevel: 0,
            category: sportsCategory,
            allowMonthly: false,
            allowYearly: false,
            allowLifetime: false,
            allowTrial: false,
            isSelfService: true,
            isContactSalesOnly: false,
            recommendationLabels: null,
            features: GetSportsStarterFeatureValues(featureByName),
            pruneOrphans: pruneOrphans
        );
        if (c0)
            created++;
        else
            updated++;

        var (sPro, c1) = await UpsertEditionAsync(
            editionRepo,
            unitOfWork,
            name: "sports-pro",
            displayNameEn: "Club Pro",
            displayNameAr: "نادي متقدم",
            tagline: "Operate your club and facilities like the pros",
            description: "Advanced facility booking, online payments, and generous quotas across multiple facilities.",
            tierLevel: 1,
            category: sportsCategory,
            allowMonthly: true,
            allowYearly: true,
            allowLifetime: false,
            allowTrial: true,
            isSelfService: true,
            isContactSalesOnly: false,
            recommendationLabels: "[\"Most Popular\"]",
            features: GetSportsProFeatureValues(featureByName),
            pruneOrphans: pruneOrphans
        );
        if (c1)
            created++;
        else
            updated++;

        var (sUltra, c2) = await UpsertEditionAsync(
            editionRepo,
            unitOfWork,
            name: "sports-ultra",
            displayNameEn: "Arena Ultra",
            displayNameAr: "أرينا الترا",
            tagline: "Unlimited scale for multi-venue sports operators",
            description: "High capacity operations with split billing, extended booking windows, and high volume reservations.",
            tierLevel: 2,
            category: sportsCategory,
            allowMonthly: true,
            allowYearly: true,
            allowLifetime: true,
            allowTrial: false,
            isSelfService: true,
            isContactSalesOnly: false,
            recommendationLabels: "[\"Best Value\"]",
            features: GetSportsUltraFeatureValues(featureByName),
            pruneOrphans: pruneOrphans
        );
        if (c2)
            created++;
        else
            updated++;

        var (sEnterprise, c3) = await UpsertEditionAsync(
            editionRepo,
            unitOfWork,
            name: "sports-enterprise",
            displayNameEn: "Enterprise Stadium",
            displayNameAr: "ستاديوم المؤسسات",
            tagline: "Custom infrastructure for federations and stadiums",
            description: "Unlimited facilities, custom integrations, dedicated infrastructure, and tailored agreements.",
            tierLevel: 3,
            category: sportsCategory,
            allowMonthly: false,
            allowYearly: false,
            allowLifetime: false,
            allowTrial: false,
            isSelfService: false,
            isContactSalesOnly: true,
            recommendationLabels: null,
            features: GetSportsEnterpriseFeatureValues(featureByName),
            pruneOrphans: pruneOrphans
        );
        if (c3)
            created++;
        else
            updated++;

        var (eCore, cCore) = await UpsertEditionAsync(
            editionRepo,
            unitOfWork,
            name: "enterprise-core",
            displayNameEn: "Enterprise Core",
            displayNameAr: "المؤسسات الأساسي",
            tagline: "Modular CRM, organization, workforce, compliance, and analytics without sports dependencies",
            description: "Domain-neutral enterprise suite combining Identity, OrganizationCore, PartyKernel, CRM, HRMS, WorkManagement, CustomFields, Compliance, Analytics, and DataTransfer.",
            tierLevel: 1,
            category: generalCategory,
            allowMonthly: false,
            allowYearly: false,
            allowLifetime: false,
            allowTrial: false,
            isSelfService: false,
            isContactSalesOnly: true,
            recommendationLabels: null,
            features: GetEnterpriseCoreFeatureValues(featureByName),
            pruneOrphans: pruneOrphans
        );
        if (cCore)
            created++;
        else
            updated++;

        var (eCommerce, cCommerce) = await UpsertEditionAsync(
            editionRepo,
            unitOfWork,
            name: "enterprise-commerce",
            displayNameEn: "Enterprise Commerce",
            displayNameAr: "المؤسسات التجاري",
            tagline: "Full enterprise operations plus CatalogPricing and Finance without venue or sports packs",
            description: "Neutral commercial edition adding CatalogPricing and multi-branch Finance billing on top of Enterprise Core with zero Venue, Academy, or SportsCore requirements.",
            tierLevel: 2,
            category: generalCategory,
            allowMonthly: false,
            allowYearly: false,
            allowLifetime: false,
            allowTrial: false,
            isSelfService: false,
            isContactSalesOnly: true,
            recommendationLabels: null,
            features: GetEnterpriseCommerceFeatureValues(featureByName),
            pruneOrphans: pruneOrphans
        );
        if (cCommerce)
            created++;
        else
            updated++;

        var (_, cInternal) = await UpsertEditionAsync(
            editionRepo,
            unitOfWork,
            name: InternalTenantConstants.ScripeInternalEditionName,
            displayNameEn: "SCRIPE Internal",
            displayNameAr: "اشتراك سكرايب الداخلي",
            tagline: "Sovereign internal operations plan for SCRIPE",
            description: "Protected internal edition for SCRIPE company operations with unlimited operational quotas and strict security safeguards.",
            tierLevel: 99,
            category: null,
            allowMonthly: false,
            allowYearly: false,
            allowLifetime: false,
            allowTrial: false,
            isSelfService: false,
            isContactSalesOnly: false,
            recommendationLabels: null,
            features: GetInternalSovereignFeatureValues(featureByName),
            isRetired: false,
            maxActiveSubscriptions: 1,
            scope: EditionScope.Internal,
            pruneOrphans: pruneOrphans
        );
        if (cInternal)
            created++;
        else
            updated++;

        const int maxAttempts = 8;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await unitOfWork.SaveChangesAsync();
                break;
            }
            catch (Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException ex)
                when (attempt < maxAttempts)
            {
                logger.LogWarning(
                    "EditionSeeder hit a concurrent-seed conflict on {Count} row(s) (attempt {Attempt}/{Max}) -- reloading and retrying",
                    ex.Entries.Count,
                    attempt,
                    maxAttempts
                );
                foreach (var entry in ex.Entries)
                {
                    object? idVal = null;
                    try
                    {
                        idVal = entry.Property("Id")?.CurrentValue;
                    }
                    catch { }
                    logger.LogWarning(
                        "EditionSeeder conflict entry: {Type}, State={State}, Id={Id}",
                        entry.Entity.GetType().FullName,
                        entry.State,
                        idVal
                    );
                    try
                    {
                        await entry.ReloadAsync();
                        if (entry.State == Microsoft.EntityFrameworkCore.EntityState.Detached)
                        {
                            logger.LogWarning(
                                "Entity {Type} {Id} was detached after reload.",
                                entry.Entity.GetType().FullName,
                                idVal
                            );
                        }
                    }
                    catch (Exception reloadEx)
                    {
                        logger.LogWarning(
                            reloadEx,
                            "Failed to reload entity {Type} {Id}",
                            entry.Entity.GetType().FullName,
                            idVal
                        );
                        entry.State = Microsoft.EntityFrameworkCore.EntityState.Detached;
                    }
                }
                await Task.Delay(50 * attempt);
            }
        }

        // ── 5. Set FallbackEditionId (Sports → Starter; Commerce → Enterprise Core) ──
        await SetFallbackAsync(editionRepo, unitOfWork, sPro, sStarter);
        await SetFallbackAsync(editionRepo, unitOfWork, sUltra, sStarter);
        await SetFallbackAsync(editionRepo, unitOfWork, sEnterprise, sStarter);
        await SetFallbackAsync(editionRepo, unitOfWork, eCommerce, eCore);
        await unitOfWork.SaveChangesAsync();

        // ── 6. Upsert prices for Pro ($49) and Ultra ($149) ───────────────────
        var pricedEditions = new[]
        {
            (
                Edition: sPro,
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
                Edition: sUltra,
                Monthly_USD: 149m,
                Yearly_USD: 1490m,
                Lifetime_USD: 2999m,
                Monthly_EUR: 139m,
                Yearly_EUR: 1390m,
                Lifetime_EUR: 2799m,
                Monthly_SAR: 559m,
                Yearly_SAR: 5590m,
                Lifetime_SAR: 11200m,
                Monthly_EGP: 7490m,
                Yearly_EGP: 74900m,
                Lifetime_EGP: 149900m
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
            "EditionSeeder: complete — {Created} created, {Updated} updated (4 sports + 2 neutral enterprise + internal edition). "
                + "Sports: Starter/Pro/Ultra/Enterprise; Neutral Enterprise (contact-sales): Core/Commerce; Internal: scripe-internal.",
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

    private static async Task<(Edition Edition, bool WasCreated)> UpsertEditionAsync(
        IEditionRepository repo,
        IEntitlementsUnitOfWork unitOfWork,
        string name,
        string displayNameEn,
        string displayNameAr,
        string tagline,
        string description,
        int tierLevel,
        EditionCategory? category,
        bool allowMonthly,
        bool allowYearly,
        bool allowLifetime,
        bool allowTrial,
        bool isSelfService,
        bool isContactSalesOnly,
        string? recommendationLabels,
        List<EditionFeature> features,
        bool isRetired = false,
        int maxActiveSubscriptions = -1,
        EditionScope scope = EditionScope.Commercial,
        bool pruneOrphans = false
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
            existing.Scope = scope;
            existing.MaxActiveSubscriptions = maxActiveSubscriptions;
            existing.AllowMonthly = allowMonthly;
            existing.AllowYearly = allowYearly;
            existing.AllowLifetime = allowLifetime;
            existing.AllowTrial = allowTrial;
            existing.TrialDurationDays = allowTrial ? 14 : 0;
            existing.IsSelfServiceEnabled = isSelfService;
            existing.IsContactSalesOnly = isContactSalesOnly;
            existing.IsRetired = isRetired; // Apply the retired state
            existing.RecommendationLabels = recommendationLabels;
            existing.EditionCategoryId = category?.Id;
            if (scope == EditionScope.Internal)
            {
                existing.FallbackEditionId = null;
            }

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
            var existingFeaturesByFeatureId = tracked
                .Features.Where(ef => !ef.IsDeleted)
                .ToDictionary(ef => ef.FeatureId);

            foreach (var feature in features)
            {
                if (
                    existingFeaturesByFeatureId.TryGetValue(
                        feature.FeatureId,
                        out var existingFeature
                    )
                )
                {
                    existingFeature.Value = feature.Value;
                    existingFeature.DisplayLabelEn = feature.DisplayLabelEn;
                    existingFeature.DisplayLabelAr = feature.DisplayLabelAr;
                    existingFeature.IsHighlight = feature.IsHighlight;
                    existingFeature.HighlightOrder = feature.HighlightOrder;
                }
                else
                {
                    await repo.UpsertFeatureValueAsync(
                        tracked.Id,
                        feature.FeatureId,
                        feature.Value,
                        feature.DisplayLabelEn,
                        feature.DisplayLabelAr,
                        feature.IsHighlight,
                        feature.HighlightOrder
                    );
                }
            }

            if (pruneOrphans)
            {
                var desiredIds = features.Select(f => f.FeatureId).ToHashSet();
                var now = DateTime.UtcNow;
                foreach (
                    var orphanEf in tracked.Features.Where(ef =>
                        !ef.IsDeleted && !desiredIds.Contains(ef.FeatureId)
                    )
                )
                {
                    orphanEf.IsActive = false;
                    orphanEf.IsDeleted = true;
                    orphanEf.DeletedAt = now;
                    orphanEf.ModifiedAt = now;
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
            Scope = scope,
            MaxActiveSubscriptions = maxActiveSubscriptions,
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
            EditionCategoryId = category?.Id,
            FallbackEditionId = null,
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

    // ── Sports & Venue specific feature sets ───────────────────────────

    public static List<EditionFeature> GetSportsStarterFeatureValues(
        Dictionary<string, Feature> features
    )
    {
        var values = GetFreeFeatureOverrides();
        values["Venue.Enabled"] = "true";
        values["Venue.AdvancedPricing.Enabled"] = "false";
        values["Venue.OnlinePayments.Enabled"] = "false";
        values["Venue.SplitBilling.Enabled"] = "false";
        values["Venue.CustomForms.Enabled"] = "false";
        values["Venue.GuestExperience.Enabled"] = "true";
        values["Venue.MaxFacilities"] = "1";
        values["Venue.MaxBookableResources"] = "3";
        values["Venue.MaxReservationsPerMonth"] = "50";
        values["Venue.MaxActiveHolds"] = "2";
        values["Venue.MaxBookingDaysInAdvance"] = "7";
        values["OrganizationCore.Enabled"] = "true";
        values["OrganizationCore.Access"] = "true";
        values["OrganizationCore.Branches.MaxPerTenant"] = "1";
        values["OrganizationCore.Departments.MaxPerTenant"] = "2";
        values["OrganizationCore.Teams.MaxPerTenant"] = "2";
        values["PartyKernel.Access"] = "true";
        values["PartyKernel.Enabled"] = "true";
        values["PartyKernel.Parties.MaxPerTenant"] = "50";
        values["Finance.Enabled"] = "true";
        values["Finance.OnlineGateways.Enabled"] = "false";
        values["CatalogPricing.Enabled"] = "true";
        values["CatalogPricing.DynamicRules.Enabled"] = "false";
        values["CatalogPricing.TaxesDiscounts.Enabled"] = "false";
        values["CRM.Enabled"] = "true";
        values["CRM.MaxLeads"] = "-1";
        values["CRM.MaxOpportunities"] = "-1";
        values["CRM.Activities.Enabled"] = "true";
        values["CRM.MaxPipelines"] = "1";
        values["CRM.Pipelines.Custom"] = "false";
        values["CRM.ManagerGrants.Enabled"] = "false";
        values["CRM.DataImport"] = "false";
        values["PartyKernel.DataImport"] = "false";
        values["Identity.BulkProvisioning"] = "false";
        values["DataTransfer.Access"] = "true";
        values["DataTransfer.Import"] = "false";
        values["DataTransfer.Export"] = "true";
        values["DataTransfer.MultiSheetMigration"] = "false";
        values["SportsCore.Enabled"] = "true";

        var labels = new Dictionary<string, (string En, string Ar)>
        {
            ["Venue.MaxFacilities"] = ("1 Facility", "منشأة واحدة"),
            ["Venue.MaxBookableResources"] = ("3 Resources", "3 موارد قابلة للحجز"),
            ["Venue.MaxReservationsPerMonth"] = ("50 Bookings / mo", "50 حجز شهرياً"),
        };
        var highlights = new Dictionary<string, int>
        {
            ["Venue.MaxFacilities"] = 1,
            ["Venue.MaxBookableResources"] = 2,
            ["Venue.MaxReservationsPerMonth"] = 3,
        };
        return BuildFeatures(features, values, labels, highlights);
    }

    public static List<EditionFeature> GetSportsProFeatureValues(
        Dictionary<string, Feature> features
    )
    {
        var values = GetStandardFeatureOverrides();
        values["Venue.Enabled"] = "true";
        values["Venue.AdvancedPricing.Enabled"] = "true";
        values["Venue.OnlinePayments.Enabled"] = "true";
        values["Venue.SplitBilling.Enabled"] = "false";
        values["Venue.CustomForms.Enabled"] = "true";
        values["Venue.GuestExperience.Enabled"] = "true";
        values["Venue.MaxFacilities"] = "3";
        values["Venue.MaxBookableResources"] = "15";
        values["Venue.MaxReservationsPerMonth"] = "500";
        values["Venue.MaxActiveHolds"] = "10";
        values["Venue.MaxBookingDaysInAdvance"] = "30";
        values["OrganizationCore.Enabled"] = "true";
        values["OrganizationCore.Access"] = "true";
        values["OrganizationCore.Branches.MaxPerTenant"] = "3";
        values["OrganizationCore.Departments.MaxPerTenant"] = "10";
        values["OrganizationCore.Teams.MaxPerTenant"] = "10";
        values["PartyKernel.Access"] = "true";
        values["PartyKernel.Enabled"] = "true";
        values["PartyKernel.Parties.MaxPerTenant"] = "500";
        values["Finance.Enabled"] = "true";
        values["Finance.OnlineGateways.Enabled"] = "true";
        values["CatalogPricing.Enabled"] = "true";
        values["CatalogPricing.DynamicRules.Enabled"] = "true";
        values["CatalogPricing.TaxesDiscounts.Enabled"] = "true";
        values["CRM.Enabled"] = "true";
        values["CRM.MaxLeads"] = "-1";
        values["CRM.MaxOpportunities"] = "-1";
        values["CRM.Activities.Enabled"] = "true";
        values["CRM.MaxPipelines"] = "1";
        values["CRM.Pipelines.Custom"] = "false";
        values["CRM.ManagerGrants.Enabled"] = "false";
        values["CRM.DataImport"] = "true";
        values["PartyKernel.DataImport"] = "true";
        values["Identity.BulkProvisioning"] = "true";
        values["DataTransfer.Access"] = "true";
        values["DataTransfer.Import"] = "true";
        values["DataTransfer.Export"] = "true";
        values["DataTransfer.MultiSheetMigration"] = "false";
        values["Academy.Enabled"] = "true";
        values["Academy.MaxAthletes"] = "250";
        values["Academy.MaxPrograms"] = "10";
        values["Academy.MaxTrainingGroups"] = "20";
        values["SportsCore.Enabled"] = "true";

        var labels = new Dictionary<string, (string En, string Ar)>
        {
            ["Venue.MaxFacilities"] = ("3 Facilities", "3 منشآت"),
            ["Venue.MaxBookableResources"] = ("15 Resources", "15 مورداً قابلاً للحجز"),
            ["Venue.MaxReservationsPerMonth"] = ("500 Bookings / mo", "500 حجز شهرياً"),
        };
        var highlights = new Dictionary<string, int>
        {
            ["Venue.MaxFacilities"] = 1,
            ["Venue.MaxBookableResources"] = 2,
            ["Venue.MaxReservationsPerMonth"] = 3,
        };
        return BuildFeatures(features, values, labels, highlights);
    }

    public static List<EditionFeature> GetSportsUltraFeatureValues(
        Dictionary<string, Feature> features
    )
    {
        var values = GetEnterpriseFeatureOverrides();
        values["Venue.Enabled"] = "true";
        values["Venue.AdvancedPricing.Enabled"] = "true";
        values["Venue.OnlinePayments.Enabled"] = "true";
        values["Venue.SplitBilling.Enabled"] = "true";
        values["Venue.CustomForms.Enabled"] = "true";
        values["Venue.GuestExperience.Enabled"] = "true";
        values["Venue.MaxFacilities"] = "10";
        values["Venue.MaxBookableResources"] = "50";
        values["Venue.MaxReservationsPerMonth"] = "2500";
        values["Venue.MaxActiveHolds"] = "50";
        values["Venue.MaxBookingDaysInAdvance"] = "90";
        values["Academy.Enabled"] = "true";
        values["Academy.MaxAthletes"] = "1000";
        values["Academy.MaxPrograms"] = "50";
        values["Academy.MaxTrainingGroups"] = "100";
        values["SportsCore.Enabled"] = "true";
        values["OrganizationCore.Enabled"] = "true";
        values["OrganizationCore.Access"] = "true";
        values["OrganizationCore.Branches.MaxPerTenant"] = "10";
        values["OrganizationCore.Departments.MaxPerTenant"] = "25";
        values["OrganizationCore.Teams.MaxPerTenant"] = "25";
        values["PartyKernel.Access"] = "true";
        values["PartyKernel.Enabled"] = "true";
        values["PartyKernel.Parties.MaxPerTenant"] = "2500";
        values["Finance.Enabled"] = "true";
        values["Finance.OnlineGateways.Enabled"] = "true";
        values["CatalogPricing.Enabled"] = "true";
        values["CatalogPricing.DynamicRules.Enabled"] = "true";
        values["CatalogPricing.TaxesDiscounts.Enabled"] = "true";
        values["CRM.Enabled"] = "true";
        values["CRM.MaxLeads"] = "-1";
        values["CRM.MaxOpportunities"] = "-1";
        values["CRM.Activities.Enabled"] = "true";
        values["CRM.MaxPipelines"] = "-1";
        values["CRM.Pipelines.Custom"] = "true";
        values["CRM.ManagerGrants.Enabled"] = "true";
        values["CRM.DataImport"] = "true";
        values["PartyKernel.DataImport"] = "true";
        values["Identity.BulkProvisioning"] = "true";
        values["DataTransfer.Access"] = "true";
        values["DataTransfer.Import"] = "true";
        values["DataTransfer.Export"] = "true";
        values["DataTransfer.MultiSheetMigration"] = "true";

        var labels = new Dictionary<string, (string En, string Ar)>
        {
            ["Venue.MaxFacilities"] = ("10 Facilities", "10 منشآت"),
            ["Venue.MaxBookableResources"] = ("50 Resources", "50 مورداً قابلاً للحجز"),
            ["Venue.MaxReservationsPerMonth"] = ("2,500 Bookings / mo", "2500 حجز شهرياً"),
        };
        var highlights = new Dictionary<string, int>
        {
            ["Venue.MaxFacilities"] = 1,
            ["Venue.MaxBookableResources"] = 2,
            ["Venue.MaxReservationsPerMonth"] = 3,
        };
        return BuildFeatures(features, values, labels, highlights);
    }

    public static List<EditionFeature> GetSportsEnterpriseFeatureValues(
        Dictionary<string, Feature> features
    )
    {
        var values = GetEnterpriseFeatureOverrides();
        values["Venue.Enabled"] = "true";
        values["Venue.AdvancedPricing.Enabled"] = "true";
        values["Venue.OnlinePayments.Enabled"] = "true";
        values["Venue.SplitBilling.Enabled"] = "true";
        values["Venue.CustomForms.Enabled"] = "true";
        values["Venue.GuestExperience.Enabled"] = "true";
        values["Venue.MaxFacilities"] = "-1";
        values["Venue.MaxBookableResources"] = "-1";
        values["Venue.MaxReservationsPerMonth"] = "-1";
        values["Venue.MaxActiveHolds"] = "-1";
        values["Venue.MaxBookingDaysInAdvance"] = "-1";
        values["Academy.Enabled"] = "true";
        values["Academy.MaxAthletes"] = "-1";
        values["Academy.MaxPrograms"] = "-1";
        values["Academy.MaxTrainingGroups"] = "-1";
        values["SportsCore.Enabled"] = "true";
        values["OrganizationCore.Enabled"] = "true";
        values["OrganizationCore.Access"] = "true";
        values["OrganizationCore.Branches.MaxPerTenant"] = "-1";
        values["OrganizationCore.Departments.MaxPerTenant"] = "-1";
        values["OrganizationCore.Teams.MaxPerTenant"] = "-1";
        values["PartyKernel.Access"] = "true";
        values["PartyKernel.Enabled"] = "true";
        values["PartyKernel.Parties.MaxPerTenant"] = "-1";
        values["Finance.Enabled"] = "true";
        values["Finance.OnlineGateways.Enabled"] = "true";
        values["CatalogPricing.Enabled"] = "true";
        values["CatalogPricing.DynamicRules.Enabled"] = "true";
        values["CatalogPricing.TaxesDiscounts.Enabled"] = "true";
        values["CRM.Enabled"] = "true";
        values["CRM.MaxLeads"] = "-1";
        values["CRM.MaxOpportunities"] = "-1";
        values["CRM.Activities.Enabled"] = "true";
        values["CRM.MaxPipelines"] = "-1";
        values["CRM.Pipelines.Custom"] = "true";
        values["CRM.ManagerGrants.Enabled"] = "true";
        values["CRM.DataImport"] = "true";
        values["PartyKernel.DataImport"] = "true";
        values["Identity.BulkProvisioning"] = "true";
        values["DataTransfer.Access"] = "true";
        values["DataTransfer.Import"] = "true";
        values["DataTransfer.Export"] = "true";
        values["DataTransfer.MultiSheetMigration"] = "true";

        var labels = new Dictionary<string, (string En, string Ar)>
        {
            ["Venue.MaxFacilities"] = ("Unlimited Facilities", "منشآت بلا حدود"),
            ["Venue.MaxBookableResources"] = ("Unlimited Resources", "موارد بلا حدود"),
            ["Venue.MaxReservationsPerMonth"] = ("Unlimited Bookings", "حجوزات بلا حدود"),
        };
        var highlights = new Dictionary<string, int>
        {
            ["Venue.MaxFacilities"] = 1,
            ["Venue.MaxBookableResources"] = 2,
            ["Venue.MaxReservationsPerMonth"] = 3,
        };
        return BuildFeatures(features, values, labels, highlights);
    }

    // ── Neutral Enterprise feature sets (non-sports, composable commerce) ─────

    /// <summary>
    /// Builds the domain-neutral <c>enterprise-core</c> feature matrix: enables horizontal
    /// operations (CRM, OrganizationCore, PartyKernel, HRMS, WorkManagement, CustomFields,
    /// Compliance, Analytics, DataTransfer) with Venue, Academy, SportsCore, CatalogPricing,
    /// and Finance disabled.
    /// </summary>
    public static List<EditionFeature> GetEnterpriseCoreFeatureValues(
        Dictionary<string, Feature> features
    )
    {
        var values = CreateNeutralEnterpriseCoreOverrides();
        var (labels, highlights) = CreateNeutralEnterpriseDisplayMetadata();
        return BuildFeatures(features, values, labels, highlights);
    }

    /// <summary>
    /// Builds the domain-neutral <c>enterprise-commerce</c> feature matrix: extends
    /// <c>enterprise-core</c> with CatalogPricing and Finance enabled while keeping Venue,
    /// Academy, and SportsCore disabled.
    /// </summary>
    public static List<EditionFeature> GetEnterpriseCommerceFeatureValues(
        Dictionary<string, Feature> features
    )
    {
        var values = CreateNeutralEnterpriseCoreOverrides();
        values["CatalogPricing.Enabled"] = "true";
        values["CatalogPricing.DynamicRules.Enabled"] = "true";
        values["CatalogPricing.TaxesDiscounts.Enabled"] = "true";
        values["Finance.Enabled"] = "true";
        values["Finance.OnlineGateways.Enabled"] = "true";
        var (labels, highlights) = CreateNeutralEnterpriseDisplayMetadata();
        return BuildFeatures(features, values, labels, highlights);
    }

    private static Dictionary<string, string> CreateNeutralEnterpriseCoreOverrides()
    {
        var values = GetEnterpriseFeatureOverrides();
        values["Venue.Enabled"] = "false";
        values["Venue.AdvancedPricing.Enabled"] = "false";
        values["Venue.OnlinePayments.Enabled"] = "false";
        values["Venue.SplitBilling.Enabled"] = "false";
        values["Venue.CustomForms.Enabled"] = "false";
        values["Venue.GuestExperience.Enabled"] = "false";
        values["Venue.MaxFacilities"] = "0";
        values["Venue.MaxBookableResources"] = "0";
        values["Venue.MaxReservationsPerMonth"] = "0";
        values["Venue.MaxActiveHolds"] = "0";
        values["Venue.MaxBookingDaysInAdvance"] = "0";
        values["Academy.Enabled"] = "false";
        values["Academy.MaxAthletes"] = "0";
        values["Academy.MaxPrograms"] = "0";
        values["Academy.MaxTrainingGroups"] = "0";
        values["SportsCore.Enabled"] = "false";
        values["FootballIntelligence.Enabled"] = "false";
        values["FootballIntelligence.MaxEvaluationTemplates"] = "0";
        values["FootballIntelligence.MaxActivePositionTrials"] = "0";
        values["CatalogPricing.Enabled"] = "false";
        values["CatalogPricing.DynamicRules.Enabled"] = "false";
        values["CatalogPricing.TaxesDiscounts.Enabled"] = "false";
        values["Finance.Enabled"] = "false";
        values["Finance.OnlineGateways.Enabled"] = "false";
        return values;
    }

    private static (
        Dictionary<string, (string En, string Ar)> Labels,
        Dictionary<string, int> Highlights
    ) CreateNeutralEnterpriseDisplayMetadata() =>
        (
            new Dictionary<string, (string En, string Ar)>
            {
                ["Identity.Admins.MaxPerTenant"] = ("Unlimited Admins", "مسؤولون بلا حدود"),
                ["OrganizationCore.Branches.MaxPerTenant"] = (
                    "Unlimited Branches",
                    "فروع بلا حدود"
                ),
                ["CRM.MaxLeads"] = ("Unlimited CRM Leads", "عملاء محتملون بلا حدود"),
            },
            new Dictionary<string, int>
            {
                ["Identity.Admins.MaxPerTenant"] = 1,
                ["OrganizationCore.Branches.MaxPerTenant"] = 2,
                ["CRM.MaxLeads"] = 3,
            }
        );

    /// <summary>
    /// Builds the internal sovereign edition matrix (<c>scripe-internal</c>):
    /// unlimited operational capacity quotas (<c>-1</c>), hardened security safeguards,
    /// platform-only Entitlements management disabled, and deferred/unshipped modules disabled.
    /// </summary>
    public static List<EditionFeature> GetInternalSovereignFeatureValues(
        Dictionary<string, Feature> features
    )
    {
        var values = GetEnterpriseFeatureOverrides();
        values["Identity.Require2FA"] = "false";
        values["Identity.TotalAdminPool"] = "-1";
        values["Identity.TotalTenantPool"] = "-1";
        values["Tenancy.MaxRetailEditions"] = "-1";
        values["Venue.GuestExperience.Enabled"] = "true";

        // Platform-only Entitlements flags remain disabled on the internal workspace.
        values["Entitlements.Enabled"] = "false";
        values["Entitlements.Editions.Enabled"] = "false";
        values["Entitlements.Features.Enabled"] = "false";
        values["Entitlements.Bundles.Enabled"] = "false";
        values["Entitlements.Subscriptions.Enabled"] = "false";
        values["Entitlements.TenantOverrides.Enabled"] = "false";
        values["Entitlements.Billing.Enabled"] = "false";
        values["Entitlements.Billing.Export.Enabled"] = "false";
        values["Entitlements.StripeConnect.Enabled"] = "false";
        values["Entitlements.Commissions.Enabled"] = "false";
        values["Entitlements.Analytics.Enabled"] = "false";
        values["Entitlements.OnboardingEngine.Enabled"] = "false";

        // Deferred, unshipped, and canary capabilities remain disabled.
        values["Plugins.Enabled"] = "false";
        values["Plugins.MaxInstalled"] = "0";
        values["Plugins.Tier1Access"] = "false";
        values["Plugins.MarketplaceBrowse"] = "false";
        values["Plugins.MarketplaceInstall"] = "false";
        values["Plugins.CustomDevelop"] = "false";
        values["Plugins.MaxApiCallsPerMinute"] = "0";
        values["Plugins.DataStoreSizeBytes"] = "0";

        values["Marketplace.Enabled"] = "false";
        values["Marketplace.SubmitApps"] = "false";
        values["Marketplace.Monetization"] = "false";
        values["Marketplace.MaxListings"] = "0";
        values["Marketplace.Reviews"] = "false";
        values["Marketplace.CommissionRatePercent"] = "0";

        values["Academy.Enabled"] = "true";
        values["Academy.MaxAthletes"] = "-1";
        values["Academy.MaxPrograms"] = "-1";
        values["Academy.MaxTrainingGroups"] = "-1";
        values["SportsCore.Enabled"] = "true";

        values["FootballIntelligence.Enabled"] = "false";
        values["FootballIntelligence.MaxEvaluationTemplates"] = "0";
        values["FootballIntelligence.MaxActivePositionTrials"] = "0";

        values["CustomFields.Cutover.communication.message-template"] = "false";

        return BuildFeatures(features, values);
    }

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
            ["Identity.CustomerAccounts.Enabled"] = "true",
            ["Identity.CustomerAccounts.MaxPerTenant"] = "5",
            ["Identity.CustomerAccounts.Unlock.Enabled"] = "false",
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
            ["Identity.VacationDelegation"] = "false",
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
            ["Venue.AdvancedPricing.Enabled"] = "false",
            ["Venue.OnlinePayments.Enabled"] = "false",
            ["Venue.SplitBilling.Enabled"] = "false",
            ["Venue.CustomForms.Enabled"] = "false",
            ["Venue.MaxFacilities"] = "0",
            ["Venue.MaxBookableResources"] = "0",
            ["Venue.MaxReservationsPerMonth"] = "0",
            ["Venue.MaxActiveHolds"] = "0",
            ["Venue.MaxBookingDaysInAdvance"] = "0",
            ["Academy.Enabled"] = "false",
            ["Academy.MaxAthletes"] = "0",
            ["Academy.MaxPrograms"] = "0",
            ["Academy.MaxTrainingGroups"] = "0",
            ["SportsCore.Enabled"] = "true",
            ["FootballIntelligence.Enabled"] = "false",
            ["FootballIntelligence.MaxEvaluationTemplates"] = "0",
            ["FootballIntelligence.MaxActivePositionTrials"] = "0",
            ["CatalogPricing.Enabled"] = "false",
            ["CatalogPricing.DynamicRules.Enabled"] = "false",
            ["CatalogPricing.TaxesDiscounts.Enabled"] = "false",
            ["Finance.Enabled"] = "false",
            ["Finance.OnlineGateways.Enabled"] = "false",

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

            // ── CRM Operations (Free tier) ──
            ["CRM.Enabled"] = "false",
            ["CRM.Pipelines.Custom"] = "false",
            ["CRM.ManagerGrants.Enabled"] = "false",
            ["CRM.Activities.Enabled"] = "false",
            ["CRM.DataImport"] = "false",
            ["CRM.MaxPipelines"] = "0",
            ["CRM.MaxLeads"] = "0",
            ["CRM.MaxOpportunities"] = "0",

            // ── Data Exchange Studio (Free tier) ──
            ["PartyKernel.DataImport"] = "false",
            ["Identity.BulkProvisioning"] = "false",
            ["DataTransfer.Access"] = "false",
            ["DataTransfer.Import"] = "false",
            ["DataTransfer.Export"] = "false",
            ["DataTransfer.MultiSheetMigration"] = "false",
        };

        var labels = new Dictionary<string, (string En, string Ar)>
        {
            ["Identity.Admins.MaxPerTenant"] = ("Up to 2 Admins", "حتى 2 مسؤولين"),
            ["Identity.CustomerAccounts.MaxPerTenant"] = (
                "Up to 5 Customer Accounts",
                "حتى 5 حسابات عملاء"
            ),
            ["Identity.Roles.MaxPerTenant"] = ("Up to 2 Roles", "حتى 2 أدوار"),
        };

        // Curated highlights for the Free plan card (what customers see first)
        var highlights = new Dictionary<string, int>
        {
            ["Identity.Admins.MaxPerTenant"] = 1,
            ["Identity.CustomerAccounts.MaxPerTenant"] = 2,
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
            ["Identity.CustomerAccounts.Enabled"] = "true",
            ["Identity.CustomerAccounts.MaxPerTenant"] = "100",
            ["Identity.CustomerAccounts.Unlock.Enabled"] = "true",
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
            ["Identity.VacationDelegation"] = "false",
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

            // ── Sports Operations Packs (Standard / Pro tier) ──
            ["Venue.Enabled"] = "true",
            ["Venue.AdvancedPricing.Enabled"] = "true",
            ["Venue.OnlinePayments.Enabled"] = "true",
            ["Venue.SplitBilling.Enabled"] = "false",
            ["Venue.CustomForms.Enabled"] = "true",
            ["Venue.MaxFacilities"] = "1",
            ["Venue.MaxBookableResources"] = "8",
            ["Venue.MaxReservationsPerMonth"] = "500",
            ["Venue.MaxActiveHolds"] = "10",
            ["Venue.MaxBookingDaysInAdvance"] = "30",
            ["CatalogPricing.Enabled"] = "true",
            ["CatalogPricing.DynamicRules.Enabled"] = "true",
            ["CatalogPricing.TaxesDiscounts.Enabled"] = "true",
            ["Finance.Enabled"] = "true",
            ["Finance.OnlineGateways.Enabled"] = "true",
            // Academy is shipped (Standard / Pro tier). FootballIntelligence remains unshipped until implemented.
            ["Academy.Enabled"] = "true",
            ["Academy.MaxAthletes"] = "250",
            ["Academy.MaxPrograms"] = "10",
            ["Academy.MaxTrainingGroups"] = "20",
            ["SportsCore.Enabled"] = "true",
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

            // ── CRM Operations (Standard tier) ──
            ["CRM.Enabled"] = "false",
            ["CRM.Pipelines.Custom"] = "false",
            ["CRM.ManagerGrants.Enabled"] = "false",
            ["CRM.Activities.Enabled"] = "false",
            ["CRM.DataImport"] = "false",
            ["CRM.MaxPipelines"] = "0",
            ["CRM.MaxLeads"] = "0",
            ["CRM.MaxOpportunities"] = "0",

            // ── Data Exchange Studio (Standard tier) ──
            ["PartyKernel.DataImport"] = "true",
            ["Identity.BulkProvisioning"] = "true",
            ["DataTransfer.Access"] = "true",
            ["DataTransfer.Import"] = "true",
            ["DataTransfer.Export"] = "true",
            ["DataTransfer.MultiSheetMigration"] = "false",
        };

        var labels = new Dictionary<string, (string En, string Ar)>
        {
            ["Identity.Admins.MaxPerTenant"] = ("Up to 25 Admins", "حتى 25 مسؤولاً"),
            ["Identity.CustomerAccounts.MaxPerTenant"] = (
                "Up to 100 Customer Accounts",
                "حتى 100 حساب عميل"
            ),
            ["Identity.Roles.MaxPerTenant"] = ("Up to 10 Roles", "حتى 10 أدوار"),
        };

        // Curated highlights for the Standard plan card
        var highlights = new Dictionary<string, int>
        {
            ["Identity.Admins.MaxPerTenant"] = 1,
            ["Identity.CustomerAccounts.MaxPerTenant"] = 2,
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
        var values = GetEnterpriseFeatureOverrides();
        var labels = new Dictionary<string, (string En, string Ar)>
        {
            ["Identity.Admins.MaxPerTenant"] = ("Unlimited Admins", "مسؤولون بلا حدود"),
            ["Identity.CustomerAccounts.MaxPerTenant"] = (
                "Unlimited Customer Accounts",
                "حسابات عملاء بلا حدود"
            ),
            ["Identity.Roles.MaxPerTenant"] = ("Unlimited Roles", "أدوار بلا حدود"),
        };

        // Curated highlights for the Enterprise plan card
        var highlights = new Dictionary<string, int>
        {
            ["Identity.Admins.MaxPerTenant"] = 1,
            ["Identity.CustomerAccounts.MaxPerTenant"] = 2,
            ["Identity.Roles.MaxPerTenant"] = 3,
        };

        return BuildFeatures(features, values, labels, highlights);
    }

    /// <summary>Returns the mutable Enterprise tier feature dictionary (for category-specific modification).</summary>
    private static Dictionary<string, string> GetEnterpriseFeatureOverrides()
    {
        return new Dictionary<string, string>
        {
            // ── Identity: Admin Management ──
            ["Identity.Admins.Enabled"] = "true",
            ["Identity.Admins.MaxPerTenant"] = "-1",
            ["Identity.Admins.Transfer.Enabled"] = "true",
            ["Identity.Admins.ResetPassword.Enabled"] = "true",
            // ── Identity: User Management ──
            ["Identity.CustomerAccounts.Enabled"] = "true",
            ["Identity.CustomerAccounts.MaxPerTenant"] = "-1",
            ["Identity.CustomerAccounts.Unlock.Enabled"] = "true",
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
            ["Identity.VacationDelegation"] = "true",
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
            ["Venue.AdvancedPricing.Enabled"] = "true",
            ["Venue.OnlinePayments.Enabled"] = "true",
            ["Venue.SplitBilling.Enabled"] = "true",
            ["Venue.CustomForms.Enabled"] = "true",
            ["Venue.GuestExperience.Enabled"] = "true",
            ["Venue.MaxFacilities"] = "-1",
            ["Venue.MaxBookableResources"] = "-1",
            ["Venue.MaxReservationsPerMonth"] = "-1",
            ["Venue.MaxActiveHolds"] = "-1",
            ["Venue.MaxBookingDaysInAdvance"] = "-1",
            ["CatalogPricing.Enabled"] = "true",
            ["CatalogPricing.DynamicRules.Enabled"] = "true",
            ["CatalogPricing.TaxesDiscounts.Enabled"] = "true",
            ["Finance.Enabled"] = "true",
            ["Finance.OnlineGateways.Enabled"] = "true",
            // Academy is shipped (Enterprise tier). FootballIntelligence remains unshipped until implemented.
            ["Academy.Enabled"] = "true",
            ["Academy.MaxAthletes"] = "-1",
            ["Academy.MaxPrograms"] = "-1",
            ["Academy.MaxTrainingGroups"] = "-1",
            ["SportsCore.Enabled"] = "true",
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

            // ── CRM Operations (Enterprise tier) ──
            ["CRM.Enabled"] = "true",
            ["CRM.Pipelines.Custom"] = "true",
            ["CRM.ManagerGrants.Enabled"] = "true",
            ["CRM.Activities.Enabled"] = "true",
            ["CRM.DataImport"] = "true",
            ["CRM.MaxPipelines"] = "-1",
            ["CRM.MaxLeads"] = "-1",
            ["CRM.MaxOpportunities"] = "-1",

            // ── Data Exchange Studio (Enterprise tier) ──
            ["PartyKernel.DataImport"] = "true",
            ["Identity.BulkProvisioning"] = "true",
            ["DataTransfer.Access"] = "true",
            ["DataTransfer.Import"] = "true",
            ["DataTransfer.Export"] = "true",
            ["DataTransfer.MultiSheetMigration"] = "true",
        };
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
            ["Identity.CustomerAccounts.Enabled"] = "true",
            ["Identity.CustomerAccounts.MaxPerTenant"] = "5",
            ["Identity.CustomerAccounts.Unlock.Enabled"] = "false",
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
            ["Identity.VacationDelegation"] = "false",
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
            ["Venue.AdvancedPricing.Enabled"] = "false",
            ["Venue.OnlinePayments.Enabled"] = "false",
            ["Venue.SplitBilling.Enabled"] = "false",
            ["Venue.CustomForms.Enabled"] = "false",
            ["Venue.MaxFacilities"] = "0",
            ["Venue.MaxBookableResources"] = "0",
            ["Venue.MaxReservationsPerMonth"] = "0",
            ["Venue.MaxActiveHolds"] = "0",
            ["Venue.MaxBookingDaysInAdvance"] = "0",
            ["Academy.Enabled"] = "false",
            ["Academy.MaxAthletes"] = "0",
            ["Academy.MaxPrograms"] = "0",
            ["Academy.MaxTrainingGroups"] = "0",
            ["SportsCore.Enabled"] = "true",
            ["FootballIntelligence.Enabled"] = "false",
            ["FootballIntelligence.MaxEvaluationTemplates"] = "0",
            ["FootballIntelligence.MaxActivePositionTrials"] = "0",
            ["CatalogPricing.Enabled"] = "false",
            ["CatalogPricing.DynamicRules.Enabled"] = "false",
            ["CatalogPricing.TaxesDiscounts.Enabled"] = "false",
            ["Finance.Enabled"] = "false",
            ["Finance.OnlineGateways.Enabled"] = "false",

            // ── CRM Operations (Free tier) ──
            ["CRM.Enabled"] = "false",
            ["CRM.Pipelines.Custom"] = "false",
            ["CRM.ManagerGrants.Enabled"] = "false",
            ["CRM.Activities.Enabled"] = "false",
            ["CRM.DataImport"] = "false",
            ["CRM.MaxPipelines"] = "0",
            ["CRM.MaxLeads"] = "0",
            ["CRM.MaxOpportunities"] = "0",

            // ── Data Exchange Studio (Free tier) ──
            ["PartyKernel.DataImport"] = "false",
            ["Identity.BulkProvisioning"] = "false",
            ["DataTransfer.Access"] = "false",
            ["DataTransfer.Import"] = "false",
            ["DataTransfer.Export"] = "false",
            ["DataTransfer.MultiSheetMigration"] = "false",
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
            ["Identity.CustomerAccounts.Enabled"] = "true",
            ["Identity.CustomerAccounts.MaxPerTenant"] = "100",
            ["Identity.CustomerAccounts.Unlock.Enabled"] = "true",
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
            ["Identity.VacationDelegation"] = "false",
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
            ["Venue.AdvancedPricing.Enabled"] = "false",
            ["Venue.OnlinePayments.Enabled"] = "false",
            ["Venue.SplitBilling.Enabled"] = "false",
            ["Venue.CustomForms.Enabled"] = "false",
            ["Venue.MaxFacilities"] = "0",
            ["Venue.MaxBookableResources"] = "0",
            ["Venue.MaxReservationsPerMonth"] = "0",
            ["Venue.MaxActiveHolds"] = "0",
            ["Venue.MaxBookingDaysInAdvance"] = "0",
            ["Academy.Enabled"] = "false",
            ["Academy.MaxAthletes"] = "0",
            ["Academy.MaxPrograms"] = "0",
            ["Academy.MaxTrainingGroups"] = "0",
            ["SportsCore.Enabled"] = "true",
            ["FootballIntelligence.Enabled"] = "false",
            ["FootballIntelligence.MaxEvaluationTemplates"] = "0",
            ["FootballIntelligence.MaxActivePositionTrials"] = "0",
            ["CatalogPricing.Enabled"] = "false",
            ["CatalogPricing.DynamicRules.Enabled"] = "false",
            ["CatalogPricing.TaxesDiscounts.Enabled"] = "false",
            ["Finance.Enabled"] = "false",
            ["Finance.OnlineGateways.Enabled"] = "false",

            // ── CRM Operations (Standard tier) ──
            ["CRM.Enabled"] = "false",
            ["CRM.Pipelines.Custom"] = "false",
            ["CRM.ManagerGrants.Enabled"] = "false",
            ["CRM.Activities.Enabled"] = "false",
            ["CRM.DataImport"] = "false",
            ["CRM.MaxPipelines"] = "0",
            ["CRM.MaxLeads"] = "0",
            ["CRM.MaxOpportunities"] = "0",

            // ── Data Exchange Studio (Standard tier) ──
            ["PartyKernel.DataImport"] = "true",
            ["Identity.BulkProvisioning"] = "true",
            ["DataTransfer.Access"] = "true",
            ["DataTransfer.Import"] = "true",
            ["DataTransfer.Export"] = "true",
            ["DataTransfer.MultiSheetMigration"] = "false",
        };
    }

    /// <summary>Returns the Standard tier display labels dictionary (mutable copy).</summary>
    private static Dictionary<string, (string En, string Ar)> GetStandardDisplayLabels() =>
        new()
        {
            ["Identity.Admins.MaxPerTenant"] = ("Up to 25 Admins", "حتى 25 مسؤولاً"),
            ["Identity.CustomerAccounts.MaxPerTenant"] = (
                "Up to 100 Customer Accounts",
                "حتى 100 حساب عميل"
            ),
            ["Identity.Roles.MaxPerTenant"] = ("Up to 10 Roles", "حتى 10 أدوار"),
        };

    /// <summary>Returns the Standard tier highlights dictionary (mutable copy).</summary>
    private static Dictionary<string, int> GetStandardHighlights() =>
        new()
        {
            ["Identity.Admins.MaxPerTenant"] = 1,
            ["Identity.CustomerAccounts.MaxPerTenant"] = 2,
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

    /// <summary>Declarative blueprint of a system edition used for catalog discovery and diffing.</summary>
    public sealed record SystemEditionSpec(
        string Name,
        string DisplayNameEn,
        string DisplayNameAr,
        int TierLevel,
        EditionScope Scope,
        Func<Dictionary<string, Feature>, List<EditionFeature>> BuildFeatureValues
    );

    /// <summary>Returns the canonical 7 system editions declared by the platform.</summary>
    public static IReadOnlyList<SystemEditionSpec> GetSystemEditionSpecs() =>
        [
            new(
                "sports-starter",
                "Club Starter",
                "نادي أساسي",
                0,
                EditionScope.Commercial,
                GetSportsStarterFeatureValues
            ),
            new(
                "sports-pro",
                "Club Pro",
                "نادي متقدم",
                1,
                EditionScope.Commercial,
                GetSportsProFeatureValues
            ),
            new(
                "sports-ultra",
                "Arena Ultra",
                "أرينا الترا",
                2,
                EditionScope.Commercial,
                GetSportsUltraFeatureValues
            ),
            new(
                "sports-enterprise",
                "Enterprise Stadium",
                "ستاديوم المؤسسات",
                3,
                EditionScope.Commercial,
                GetSportsEnterpriseFeatureValues
            ),
            new(
                "enterprise-core",
                "Enterprise Core",
                "المؤسسات الأساسي",
                1,
                EditionScope.Commercial,
                GetEnterpriseCoreFeatureValues
            ),
            new(
                "enterprise-commerce",
                "Enterprise Commerce",
                "المؤسسات التجاري",
                2,
                EditionScope.Commercial,
                GetEnterpriseCommerceFeatureValues
            ),
            new(
                InternalTenantConstants.ScripeInternalEditionName,
                "SCRIPE Internal",
                "اشتراك سكرايب الداخلي",
                99,
                EditionScope.Internal,
                GetInternalSovereignFeatureValues
            ),
        ];
}
