using Core.Application.Abstractions;
using Core.Domain.Enums;
using CRM.Application.DTOs.Reports;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Queries.Reports;

/// <summary>
/// Currency conversion and pipeline stage aggregation helper for <see cref="GetPipelineReportQueryHandler"/>.
/// </summary>
internal static class PipelineReportMetricsCalculator
{
    private static readonly Dictionary<string, decimal> FallbackUsdRates = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        ["USD"] = 1.0000m,
        ["EUR"] = 0.9200m,
        ["GBP"] = 0.7900m,
        ["SAR"] = 3.7500m,
        ["AED"] = 3.6725m,
        ["EGP"] = 49.5000m,
        ["QAR"] = 3.6400m,
        ["KWD"] = 0.3070m,
        ["BHD"] = 0.3760m,
        ["OMR"] = 0.3850m,
        ["JOD"] = 0.7090m,
        ["TRY"] = 34.2000m,
    };

    public static Task<IReadOnlyList<CurrencyPipelineBreakdownDto>> BuildCurrencyBreakdownsAsync(
        IReadOnlyList<CrmOpportunity> visibleOpportunities,
        List<CrmPipelineStage> orderedStages,
        int proposalSortOrder,
        bool isAmountMasked,
        string? requestedCurrencyCode,
        ICurrencyExchangeService? currencyExchangeService
    )
    {
        var buckets = visibleOpportunities
            .Select(o => new CrmOpportunityStageAggregate(
                string.IsNullOrWhiteSpace(o.CurrencyCode)
                    ? "SAR"
                    : o.CurrencyCode.Trim().ToUpperInvariant(),
                o.Status,
                o.StageKey,
                1,
                o.EstimatedAmount
            ))
            .ToList();

        return BuildCurrencyBreakdownsFromBucketsAsync(
            buckets,
            orderedStages,
            proposalSortOrder,
            isAmountMasked,
            requestedCurrencyCode,
            currencyExchangeService
        );
    }

    public static async Task<
        IReadOnlyList<CurrencyPipelineBreakdownDto>
    > BuildCurrencyBreakdownsFromBucketsAsync(
        IReadOnlyList<CrmOpportunityStageAggregate> stageBuckets,
        List<CrmPipelineStage> orderedStages,
        int proposalSortOrder,
        bool isAmountMasked,
        string? requestedCurrencyCode,
        ICurrencyExchangeService? currencyExchangeService
    )
    {
        var requestedTargetCurrency = string.IsNullOrWhiteSpace(requestedCurrencyCode)
            ? null
            : requestedCurrencyCode.Trim().ToUpperInvariant();

        var rateCache = new Dictionary<(string From, string To), decimal>();
        var projected = new List<(
            string Currency,
            OpportunityStatus Status,
            string StageKey,
            int DealCount,
            decimal EstimatedAmount
        )>(stageBuckets.Count);

        foreach (var b in stageBuckets)
        {
            var nativeCurrency = string.IsNullOrWhiteSpace(b.CurrencyCode)
                ? "SAR"
                : b.CurrencyCode.Trim().ToUpperInvariant();

            if (
                string.IsNullOrEmpty(requestedTargetCurrency)
                || string.Equals(nativeCurrency, requestedTargetCurrency, StringComparison.Ordinal)
            )
            {
                projected.Add((nativeCurrency, b.Status, b.StageKey, b.DealCount, b.TotalAmount));
                continue;
            }

            var converted = await TryConvertCurrencyAsync(
                b.TotalAmount,
                nativeCurrency,
                requestedTargetCurrency,
                currencyExchangeService,
                rateCache
            );
            projected.Add(
                converted.HasValue
                    ? (requestedTargetCurrency, b.Status, b.StageKey, b.DealCount, converted.Value)
                    : (nativeCurrency, b.Status, b.StageKey, b.DealCount, b.TotalAmount)
            );
        }

        var currencyGroups = projected
            .GroupBy(o => o.Currency)
            .OrderByDescending(g => g.Sum(x => x.DealCount))
            .ToList();
        if (currencyGroups.Count == 0)
        {
            var defaultCode = string.IsNullOrWhiteSpace(requestedCurrencyCode)
                ? "SAR"
                : requestedCurrencyCode.Trim().ToUpperInvariant();
            var emptyStages = orderedStages
                .Select(s => new StageReportItemDto(
                    StageKey: s.StageKey,
                    LabelEn: s.LabelEn,
                    LabelAr: s.LabelAr,
                    SortOrder: s.SortOrder,
                    WinProbabilityPercent: s.ProbabilityPercent,
                    RequiresVerifiedContact: s.RequiresVerifiedContact(proposalSortOrder),
                    DealCount: 0,
                    TotalAmount: 0m,
                    WeightedAmount: 0m,
                    CurrencyCode: defaultCode
                ))
                .ToList();

            return
            [
                new CurrencyPipelineBreakdownDto(
                    CurrencyCode: defaultCode,
                    TotalOpenAmount: 0m,
                    TotalWeightedAmount: 0m,
                    TotalWonAmount: 0m,
                    TotalLostAmount: 0m,
                    OpenDealsCount: 0,
                    WonDealsCount: 0,
                    LostDealsCount: 0,
                    Stages: emptyStages
                ),
            ];
        }

        var breakdowns = new List<CurrencyPipelineBreakdownDto>(currencyGroups.Count);
        foreach (var group in currencyGroups)
        {
            var currency = group.Key;
            var openOpps = group.Where(o => o.Status == OpportunityStatus.Open).ToList();
            var wonOpps = group.Where(o => o.Status == OpportunityStatus.Won).ToList();
            var lostOpps = group.Where(o => o.Status == OpportunityStatus.Lost).ToList();

            var stageDtos = orderedStages
                .Select(s =>
                {
                    var stageDeals = openOpps
                        .Where(o =>
                            string.Equals(
                                o.StageKey,
                                s.StageKey,
                                StringComparison.OrdinalIgnoreCase
                            )
                        )
                        .ToList();
                    var rawTotal = isAmountMasked ? 0m : stageDeals.Sum(o => o.EstimatedAmount);
                    var probFactor = (s.ProbabilityPercent ?? 0m) / 100m;
                    var weighted = Math.Round(rawTotal * probFactor, 2);

                    return new StageReportItemDto(
                        StageKey: s.StageKey,
                        LabelEn: s.LabelEn,
                        LabelAr: s.LabelAr,
                        SortOrder: s.SortOrder,
                        WinProbabilityPercent: s.ProbabilityPercent,
                        RequiresVerifiedContact: s.RequiresVerifiedContact(proposalSortOrder),
                        DealCount: stageDeals.Sum(o => o.DealCount),
                        TotalAmount: rawTotal,
                        WeightedAmount: weighted,
                        CurrencyCode: currency
                    );
                })
                .ToList();

            breakdowns.Add(
                new CurrencyPipelineBreakdownDto(
                    CurrencyCode: currency,
                    TotalOpenAmount: isAmountMasked ? 0m : openOpps.Sum(o => o.EstimatedAmount),
                    TotalWeightedAmount: stageDtos.Sum(s => s.WeightedAmount),
                    TotalWonAmount: isAmountMasked ? 0m : wonOpps.Sum(o => o.EstimatedAmount),
                    TotalLostAmount: isAmountMasked ? 0m : lostOpps.Sum(o => o.EstimatedAmount),
                    OpenDealsCount: openOpps.Sum(o => o.DealCount),
                    WonDealsCount: wonOpps.Sum(o => o.DealCount),
                    LostDealsCount: lostOpps.Sum(o => o.DealCount),
                    Stages: stageDtos
                )
            );
        }

        return breakdowns;
    }

    private static async Task<decimal?> TryConvertCurrencyAsync(
        decimal amount,
        string fromCurrency,
        string targetCurrency,
        ICurrencyExchangeService? currencyExchangeService,
        Dictionary<(string From, string To), decimal> rateCache
    )
    {
        if (string.Equals(fromCurrency, targetCurrency, StringComparison.OrdinalIgnoreCase))
            return amount;

        var key = (fromCurrency, targetCurrency);
        if (!rateCache.TryGetValue(key, out var rate))
        {
            rate = 0m;
            if (
                currencyExchangeService != null
                && Enum.TryParse<Currency>(fromCurrency, true, out var fromEnum)
                && Enum.TryParse<Currency>(targetCurrency, true, out var toEnum)
            )
            {
                var liveRate = await currencyExchangeService.GetExchangeRateAsync(fromEnum, toEnum);
                if (liveRate > 0m)
                    rate = liveRate;
            }

            if (
                rate <= 0m
                && FallbackUsdRates.TryGetValue(fromCurrency, out var fromUsd)
                && FallbackUsdRates.TryGetValue(targetCurrency, out var toUsd)
                && fromUsd > 0m
            )
            {
                rate = toUsd / fromUsd;
            }

            rateCache[key] = rate;
        }

        return rate > 0m ? Math.Round(amount * rate, 2) : null;
    }
}
