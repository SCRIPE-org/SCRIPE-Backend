
using Core.Application.Abstractions;
using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Providers;

/// <summary>
/// Real implementation of IPublicEditionProvider.
/// Queries the Entitlements database for public-facing, self-service-enabled editions
/// with full pricing and feature data for the signup plan picker + comparison table.
///
/// Filters: IsSystem=true, !IsRetired, !IsDeleted, IsSelfServiceEnabled=true OR IsContactSalesOnly=true.
/// Returns editions ordered by TierLevel, features ordered by Category then SortOrder.
///
/// Pricing resolution (per currency param):
///   1. Exact match (currency, BillingCycle) from EditionPrices
///   2. Falls back to USD if no row for the requested currency
/// </summary>
public sealed class PublicEditionProvider : IPublicEditionProvider
{
    private readonly IEditionRepository _editionRepo;
    private readonly IEditionCategoryRepository _categoryRepo;

    public PublicEditionProvider(
        IEditionRepository editionRepo,
        IEditionCategoryRepository categoryRepo)
    {
        _editionRepo = editionRepo;
        _categoryRepo = categoryRepo;
    }

    // ── GetPublicEditionsAsync ─────────────────────────────────────────────────

    public async Task<IReadOnlyList<PublicEditionDto>> GetPublicEditionsAsync(
        string? categoryKey = null,
        string currency = "USD",
        string lang = "en",
        CancellationToken ct = default)
    {
        var requestedCurrency = ParseCurrency(currency);

        IQueryable<Edition> query = _editionRepo.AsNoTracking()
            .Where(e => !e.IsDeleted)
            .Where(e => !e.IsRetired)
            .Where(e => e.IsSelfServiceEnabled || e.IsContactSalesOnly)
            .Include(e => e.EditionCategory)
            .Include(e => e.Prices)
            .Include(e => e.Features)
                .ThenInclude(ef => ef.Feature);

        if (!string.IsNullOrWhiteSpace(categoryKey))
        {
            query = query.Where(e => e.EditionCategory != null &&
                                     e.EditionCategory.Name == categoryKey);
        }

        var editions = await query
            .OrderBy(e => e.EditionCategory != null ? e.EditionCategory.SortOrder : int.MaxValue)
            .ThenBy(e => e.TierLevel)
            .ThenBy(e => e.Name)
            .ToListAsync(ct);

        return editions.Select(e => MapEditionToDto(e, requestedCurrency, lang)).ToList();
    }

    // ── GetPublicCategoriesAsync ───────────────────────────────────────────────

    public async Task<IReadOnlyList<PublicCategoryDto>> GetPublicCategoriesAsync(
        string currency = "USD",
        string lang = "en",
        CancellationToken ct = default)
    {
        var requestedCurrency = ParseCurrency(currency);

        var categories = await _categoryRepo.AsNoTracking()
            .Where(c => !c.IsDeleted)
            .Where(c => c.IsSystem)
            .Include(c => c.Editions.Where(e => !e.IsDeleted && !e.IsRetired && (e.IsSelfServiceEnabled || e.IsContactSalesOnly)))
                .ThenInclude(e => e.Prices)
            .OrderBy(c => c.SortOrder)
            .ToListAsync(ct);

        return categories.Select(c => MapCategoryToDto(c, requestedCurrency, lang)).ToList();
    }

    // ── Mappers ───────────────────────────────────────────────────────────────

    private static PublicEditionDto MapEditionToDto(Edition e, Currency requestedCurrency, string lang)
    {
        var isAr = lang.StartsWith("ar", StringComparison.OrdinalIgnoreCase);

        // ── Pricing (currency-aware) ─────────────────────────────────────────
        var monthly = ResolvePrice(e.Prices, BillingCycle.Monthly, requestedCurrency);
        var yearly  = ResolvePrice(e.Prices, BillingCycle.Yearly,  requestedCurrency);
        var resolvedCurrency = (monthly ?? yearly)?.Currency ?? requestedCurrency;

        // ── Features ─────────────────────────────────────────────────────────
        var orderedFeatures = e.Features
            .Where(ef => ef.Feature.IsVisibleInUI)
            .OrderBy(ef => ef.Feature.Category ?? "zzz")
            .ThenBy(ef => ef.Feature.SortOrder)
            .ThenBy(ef => ef.Feature.DisplayNameEn ?? ef.Feature.Name)
            .ToList();

        var allFeatures  = orderedFeatures.Select(ef => MapFeature(ef, isAr)).ToList();
        var highlightFeatures = orderedFeatures
            .Where(ef => ef.IsHighlight)
            .OrderBy(ef => ef.HighlightOrder)
            .ToList();
        var topFeatures = (highlightFeatures.Count > 0 ? highlightFeatures : orderedFeatures.Take(5))
            .Select(ef => MapFeature(ef, isAr))
            .ToList();

        // ── Badge & Recommendation ────────────────────────────────────────────
        string? badge = null;
        bool isRecommended = false;
        if (!string.IsNullOrWhiteSpace(e.RecommendationLabels))
        {
            try
            {
                var labels = System.Text.Json.JsonSerializer.Deserialize<List<string>>(e.RecommendationLabels);
                if (labels is { Count: > 0 })
                {
                    badge = labels[0];
                    isRecommended = true;
                }
            }
            catch { /* Invalid JSON — skip */ }
        }

        // ── Checkout mode (server-authoritative — never inferred on frontend) ──
        var hasPricedPlans = e.Prices.Any(p => p.Amount > 0);
        string checkoutMode = e.IsContactSalesOnly ? "contact-sales"
            : !hasPricedPlans               ? "free"
            : e.AllowTrial && e.TrialDurationDays > 0 ? "trial"
            : "checkout";

        // ── PriceDisplay (frontend branching signal) ──────────────────────────
        string priceDisplay = e.IsContactSalesOnly ? "custom"
            : !hasPricedPlans ? "free"
            : "amount";

        return new PublicEditionDto(
            Id:                 EncryptId(e.Id),
            Name:               (isAr ? e.DisplayNameAr : e.DisplayNameEn) ?? e.DisplayNameEn ?? e.Name,
            Tagline:            e.Tagline,
            Tier:               e.TierLevel,
            CategoryKey:        e.EditionCategory?.Name,
            CategoryDisplayName: isAr
                ? e.EditionCategory?.DisplayNameAr ?? e.EditionCategory?.DisplayNameEn
                : e.EditionCategory?.DisplayNameEn,
            MonthlyPrice:       monthly?.Amount,
            AnnualPrice:        yearly?.Amount,
            Currency:           resolvedCurrency.ToString(),
            PriceDisplay:       priceDisplay,
            TrialDays:          e.AllowTrial ? e.TrialDurationDays : 0,
            Badge:              badge,
            TopFeatures:        topFeatures,
            AllFeatures:        allFeatures,
            CheckoutMode:       checkoutMode,
            IsRecommended:      isRecommended
        );
    }

    private static PublicCategoryDto MapCategoryToDto(EditionCategory c, Currency requestedCurrency, string lang)
    {
        var isAr = lang.StartsWith("ar", StringComparison.OrdinalIgnoreCase);

        // "from price" = lowest monthly price in this category for the requested currency
        decimal? fromPrice = null;
        Currency resolvedCurrency = requestedCurrency;

        foreach (var edition in c.Editions)
        {
            if (edition.IsContactSalesOnly) continue;
            var price = ResolvePrice(edition.Prices, BillingCycle.Monthly, requestedCurrency);
            if (price is null) continue;
            if (fromPrice is null || price.Amount < fromPrice)
            {
                fromPrice = price.Amount;
                resolvedCurrency = price.Currency;
            }
        }

        return new PublicCategoryDto(
            Id:               EncryptId(c.Id),
            Key:              c.Name,
            DisplayName:      (isAr ? c.DisplayNameAr : c.DisplayNameEn) ?? c.DisplayNameEn,
            Description:      c.Description,
            DescriptionAr:    c.DescriptionAr,
            IconKey:          c.IconKey,
            FromPriceMonthly: fromPrice == 0 ? null : fromPrice,  // $0 = free tier, suppress it
            Currency:         resolvedCurrency.ToString(),
            SortOrder:        c.SortOrder
        );
    }

    private static PublicFeatureDto MapFeature(EditionFeature ef, bool isAr) => new(
        Name:            (isAr ? ef.Feature.DisplayNameAr : ef.Feature.DisplayNameEn) ?? ef.Feature.DisplayNameEn ?? ef.Feature.Name,
        NameAr:          ef.Feature.DisplayNameAr,
        Description:     ef.Feature.Description,
        Category:        ef.Feature.Category ?? "General",
        ValueType:       ef.Feature.ValueType.ToString(),
        Value:           ef.Value,
        SortOrder:       ef.Feature.SortOrder,
        DisplayLabelEn:  ef.DisplayLabelEn,
        DisplayLabelAr:  ef.DisplayLabelAr,
        IsMarketingOnly: ef.Feature.IsMarketingOnly
    );

    // ── Helpers ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Resolve price for (billingCycle, currency): prefer exact match, fall back to USD.
    /// </summary>
    private static EditionPrice? ResolvePrice(
        IEnumerable<EditionPrice> prices,
        BillingCycle cycle,
        Currency currency)
    {
        var exact = prices.FirstOrDefault(p => p.BillingCycle == cycle && p.Currency == currency);
        if (exact is not null) return exact;
        // Fallback to USD only (no live conversion in v1 per G8)
        if (currency != Currency.USD)
            return prices.FirstOrDefault(p => p.BillingCycle == cycle && p.Currency == Currency.USD);
        return null;
    }

    private static Currency ParseCurrency(string code) =>
        Enum.TryParse<Currency>(code, ignoreCase: true, out var c) ? c : Currency.USD;

    /// <summary>
    /// Encrypt the ID for public-facing API responses (base64url, consistent with rest of codebase).
    /// </summary>
    private static string EncryptId(Guid id)
        => Convert.ToBase64String(id.ToByteArray())
               .Replace('+', '-').Replace('/', '_').TrimEnd('=');
}
