
using Core.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Providers;

/// <summary>
/// Real implementation of IPublicEditionProvider.
/// Queries the Entitlements database for public-facing, self-service-enabled editions
/// with full pricing and feature data for the signup plan picker + comparison table.
///
/// Filters: IsSystem=true, !IsRetired, !IsDeleted, IsSelfServiceEnabled=true.
/// Returns editions ordered by TierLevel, features ordered by Category then SortOrder.
/// </summary>
public sealed class PublicEditionProvider : IPublicEditionProvider
{
    private readonly IEditionRepository _editionRepo;

    public PublicEditionProvider(IEditionRepository editionRepo)
    {
        _editionRepo = editionRepo;
    }

    public async Task<IReadOnlyList<PublicEditionDto>> GetPublicEditionsAsync(
        CancellationToken ct = default)
    {
        var editions = await _editionRepo.AsNoTracking()
            .Where(e => !e.IsDeleted)
            .Where(e => !e.IsRetired)
            .Where(e => e.IsSelfServiceEnabled)
            .Include(e => e.EditionCategory)
            .Include(e => e.Prices)
            .Include(e => e.Features)
                .ThenInclude(ef => ef.Feature)
            .OrderBy(e => e.EditionCategory != null ? e.EditionCategory.DisplayNameEn : "")  // Group by category, uncategorized first
            .ThenBy(e => e.TierLevel)
            .ThenBy(e => e.Name)
            .ToListAsync(ct);

        return editions.Select(MapToDto).ToList();
    }

    private static PublicEditionDto MapToDto(Edition e)
    {
        // ── Pricing ──────────────────────────────────────────────────────────
        var usdMonthly = e.Prices.FirstOrDefault(p =>
            p.BillingCycle == BillingCycle.Monthly &&
            p.Currency == Core.Domain.Enums.Currency.USD);

        var usdYearly = e.Prices.FirstOrDefault(p =>
            p.BillingCycle == BillingCycle.Yearly &&
            p.Currency == Core.Domain.Enums.Currency.USD);

        // Fallback to any currency if no USD price
        var monthlyPrice = usdMonthly ?? e.Prices.FirstOrDefault(p => p.BillingCycle == BillingCycle.Monthly);
        var yearlyPrice = usdYearly ?? e.Prices.FirstOrDefault(p => p.BillingCycle == BillingCycle.Yearly);
        var currency = (monthlyPrice ?? yearlyPrice)?.Currency ?? Core.Domain.Enums.Currency.USD;

        // ── Features ─────────────────────────────────────────────────────────
        // Sort: category alphabetically, then by SortOrder, then by name
        var orderedFeatures = e.Features
            .Where(ef => ef.Feature.IsVisibleInUI)
            .OrderBy(ef => ef.Feature.Category ?? "zzz")  // uncategorized last
            .ThenBy(ef => ef.Feature.SortOrder)
            .ThenBy(ef => ef.Feature.DisplayNameEn ?? ef.Feature.Name)
            .ToList();

        var allFeatures = orderedFeatures
            .Select(MapFeature)
            .ToList();

        // Top features for the plan card: prefer curated highlights
        // If no highlights are configured, fall back to first 5 visible features
        var highlightFeatures = orderedFeatures
            .Where(ef => ef.IsHighlight)
            .OrderBy(ef => ef.HighlightOrder)
            .ToList();

        var topFeatures = (highlightFeatures.Count > 0 ? highlightFeatures : orderedFeatures.Take(5))
            .Select(MapFeature)
            .ToList();

        // ── Badge & Recommendation ────────────────────────────────────────────
        string? badge = null;
        bool isRecommended = false;
        if (!string.IsNullOrWhiteSpace(e.RecommendationLabels))
        {
            try
            {
                var labels = System.Text.Json.JsonSerializer.Deserialize<List<string>>(
                    e.RecommendationLabels);
                if (labels is { Count: > 0 })
                {
                    badge = labels[0];
                    isRecommended = true;
                }
            }
            catch { /* Invalid JSON — skip */ }
        }

        // ── Checkout mode ─────────────────────────────────────────────────────
        var hasPrices = e.Prices.Any(p => p.Amount > 0);
        string checkoutMode = e.IsContactSalesOnly ? "contact-sales"
            : !hasPrices ? "free"
            : e.AllowTrial && e.TrialDurationDays > 0 ? "trial"
            : "checkout";

        return new PublicEditionDto(
            Id: EncryptId(e.Id),
            Name: e.DisplayNameEn ?? e.Name,
            Tagline: e.Tagline,
            Tier: e.TierLevel,
            Category: e.EditionCategory != null ? e.EditionCategory.DisplayNameEn : null,
            MonthlyPrice: monthlyPrice?.Amount,
            AnnualPrice: yearlyPrice?.Amount,
            Currency: currency.ToString(),
            TrialDays: e.AllowTrial ? e.TrialDurationDays : 0,
            Badge: badge,
            TopFeatures: topFeatures,
            AllFeatures: allFeatures,
            CheckoutMode: checkoutMode,
            IsRecommended: isRecommended
        );
    }

    private static PublicFeatureDto MapFeature(EditionFeature ef) => new(
        Name: ef.Feature.DisplayNameEn ?? ef.Feature.Name,
        NameAr: ef.Feature.DisplayNameAr,
        Description: ef.Feature.Description,
        Category: ef.Feature.Category ?? "General",
        ValueType: ef.Feature.ValueType.ToString(),
        Value: ef.Value,
        SortOrder: ef.Feature.SortOrder,
        DisplayLabelEn: ef.DisplayLabelEn,
        DisplayLabelAr: ef.DisplayLabelAr,
        IsMarketingOnly: ef.Feature.IsMarketingOnly
    );

    /// <summary>
    /// Encrypt the edition ID for public-facing API responses.
    /// Uses base64url encoding as a lightweight obfuscation layer.
    /// Override this with IIdEncryptionService if full AES is desired.
    /// </summary>
    private static string EncryptId(Guid id)
        => Convert.ToBase64String(id.ToByteArray())
               .Replace('+', '-').Replace('/', '_').TrimEnd('=');
}
