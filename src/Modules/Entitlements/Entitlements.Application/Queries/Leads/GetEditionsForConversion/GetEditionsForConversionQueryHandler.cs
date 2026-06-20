using Entitlements.Application.Queries.Leads.GetEditionsForConversion;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Domain.Enums;
using AstraFlow.Mediator;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Leads.GetEditionsForConversion;

/// <summary>
/// Returns all active non-retired system editions available for lead-to-tenant conversion.
/// Includes pricing and the IsContactSalesOnly flag so the wizard can adapt its UI.
/// </summary>
public sealed class GetEditionsForConversionQueryHandler
    : IRequestHandler<GetEditionsForConversionQuery, Result<List<EditionForConversionResponse>>>
{
    private readonly IEditionRepository _editionRepo;
    private readonly IIdEncryptionService _idEncryption;

    public GetEditionsForConversionQueryHandler(
        IEditionRepository editionRepo,
        IIdEncryptionService idEncryption)
    {
        _editionRepo = editionRepo;
        _idEncryption = idEncryption;
    }

    public async Task<Result<List<EditionForConversionResponse>>> Handle(
        GetEditionsForConversionQuery request,
        CancellationToken ct)
    {
        // Fetch all non-retired system editions (page size large enough to get all)
        var (items, _) = await _editionRepo.GetPagedAsync(
            page: 1,
            pageSize: 200,
            search: null,
            includeRetired: false,
            visibleToTenantId: null,
            excludeSystemEditions: false,
            ct: ct);

        // Only active system editions (not reseller editions) available for admin conversion
        var eligible = items
            .Where(e => e.IsSystem && !e.IsRetired)
            .OrderBy(e => e.TierLevel)
            .ThenBy(e => e.DisplayNameEn ?? e.Name)
            .ToList();

        var responses = eligible.Select(edition =>
        {
            // Find USD monthly/yearly prices
            var usdMonthly = edition.Prices
                .FirstOrDefault(p => p.Currency == Currency.USD && p.BillingCycle == BillingCycle.Monthly);
            var usdYearly = edition.Prices
                .FirstOrDefault(p => p.Currency == Currency.USD && p.BillingCycle == BillingCycle.Yearly);

            // Default currency from first price record
            var defaultCurrencyStr = edition.Prices.FirstOrDefault()?.Currency.ToString();

            // Feature count (count of only active/non-deleted/non-false features)
            var featureCount = edition.Features.Count(ef =>
                !ef.IsDeleted &&
                !string.IsNullOrWhiteSpace(ef.Value) &&
                ef.Value != "false" &&
                ef.Value != "0");

            return new EditionForConversionResponse(
                Id: _idEncryption.Encrypt(edition.Id),
                Name: edition.Name,
                DisplayNameEn: edition.DisplayNameEn ?? edition.Name,
                DisplayNameAr: edition.DisplayNameAr,
                CategoryKey: edition.EditionCategory?.Name,
                IsContactSalesOnly: edition.IsContactSalesOnly,
                MonthlyPrice: edition.IsContactSalesOnly ? null : usdMonthly?.Amount,
                YearlyPrice: edition.IsContactSalesOnly ? null : usdYearly?.Amount,
                DefaultCurrency: defaultCurrencyStr ?? "USD",
                FeatureCount: featureCount,
                IsFeatured: false // Can be surfaced later via RecommendationLabels
            );
        }).ToList();

        return responses;
    }
}
