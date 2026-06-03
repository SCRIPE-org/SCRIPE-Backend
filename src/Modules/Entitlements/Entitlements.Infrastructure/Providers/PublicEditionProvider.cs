using Core.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Providers;

/// <summary>
/// Real implementation of IPublicEditionProvider.
/// Queries the Entitlements database for public-facing, self-service-enabled editions
/// with pricing info for the signup plan picker.
///
/// Filters: IsSystem=true (platform editions only), !IsRetired, !IsDeleted,
/// IsSelfServiceEnabled=true.
///
/// Returns editions ordered by TierLevel, with the first 5 visible features
/// as human-readable "top features".
/// </summary>
public sealed class PublicEditionProvider : IPublicEditionProvider
{
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;

    public PublicEditionProvider(
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption)
    {
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
    }

    public async Task<IReadOnlyList<PublicEditionDto>> GetPublicEditionsAsync(
        CancellationToken ct = default)
    {
        // Query all self-service-enabled system editions with pricing and features
        var editions = await _editionRepo.AsNoTracking()
            .Where(e => !e.IsDeleted)
            .Where(e => !e.IsRetired)
            .Where(e => e.IsSystem)              // Only platform editions (not reseller)
            .Where(e => e.IsSelfServiceEnabled)   // Only self-service (not admin-assigned-only)
            .Include(e => e.Prices)
            .Include(e => e.Features)
                .ThenInclude(ef => ef.Feature)
            .OrderBy(e => e.TierLevel)
            .ThenBy(e => e.Name)
            .ToListAsync(ct);

        return editions.Select(MapToDto).ToList();
    }

    private PublicEditionDto MapToDto(Edition e)
    {
        // Get USD pricing (fallback to first currency available)
        var monthlyPrice = e.Prices
            .FirstOrDefault(p => p.BillingCycle == BillingCycle.Monthly
                && p.Currency == Core.Domain.Enums.Currency.USD);
        var yearlyPrice = e.Prices
            .FirstOrDefault(p => p.BillingCycle == BillingCycle.Yearly
                && p.Currency == Core.Domain.Enums.Currency.USD);

        // If no USD prices, try any currency
        monthlyPrice ??= e.Prices
            .FirstOrDefault(p => p.BillingCycle == BillingCycle.Monthly);
        yearlyPrice ??= e.Prices
            .FirstOrDefault(p => p.BillingCycle == BillingCycle.Yearly);

        var currency = monthlyPrice?.Currency ?? yearlyPrice?.Currency
            ?? Core.Domain.Enums.Currency.USD;

        // Determine if it's free (no price records at all)
        var hasPrices = e.Prices.Any(p => p.Amount > 0);

        // Top features — pick the first 5 visible features with a display name
        var topFeatures = e.Features
            .Where(ef => ef.Feature.IsVisibleInUI)
            .OrderBy(ef => ef.Feature.SortOrder)
            .Take(5)
            .Select(ef => ef.Feature.DisplayNameEn ?? ef.Feature.Name)
            .ToList();

        // Determine checkout mode
        string checkoutMode;
        if (e.IsContactSalesOnly)
            checkoutMode = "contact-sales";
        else if (!hasPrices)
            checkoutMode = "free";
        else if (e.AllowTrial && e.TrialDurationDays > 0)
            checkoutMode = "trial";
        else
            checkoutMode = "checkout";

        // Parse recommendation labels (JSON array)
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
                    badge = labels[0]; // First badge as the primary badge
                    isRecommended = true;
                }
            }
            catch
            {
                // Invalid JSON — skip
            }
        }

        return new PublicEditionDto(
            Id: _idEncryption.Encrypt(e.Id),
            Name: e.DisplayNameEn ?? e.Name,
            Tagline: e.Tagline,
            Tier: e.TierLevel,
            MonthlyPrice: monthlyPrice?.Amount,
            AnnualPrice: yearlyPrice?.Amount,
            Currency: currency.ToString(),
            TrialDays: e.AllowTrial ? e.TrialDurationDays : 0,
            Badge: badge,
            TopFeatures: topFeatures,
            CheckoutMode: checkoutMode,
            IsRecommended: isRecommended
        );
    }
}
