using Core.Application.Abstractions;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Enums;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Services;

/// <summary>
/// Shared bounded query, currency conversion, KPI aggregation, and FLS-redaction builder
/// for subscription exports and <c>entitlements.subscriptions</c> report datasets.
/// </summary>
public static class SubscriptionExportDataBuilder
{
    public const int DefaultMaxRows = 50_000;
    private const int PageSize = 500;

    /// <summary>
    /// Queries commercial subscriptions in bounded <c>AsNoTracking()</c> pages up to <paramref name="maxRows"/>
    /// and returns a fully computed, FLS-redacted <see cref="SubscriptionExportData"/> payload.
    /// </summary>
    public static async Task<SubscriptionExportData> BuildCommercialAsync(
        ISubscriptionRepository subscriptionRepo,
        ITenantInfoResolver tenantInfoResolver,
        ICurrencyExchangeService exchangeService,
        ICurrentUser currentUser,
        IRestrictedFieldsResolver? restrictedFieldsResolver,
        string? statusFilter = null,
        string? typeFilter = null,
        string? editionFilter = null,
        string? displayCurrency = null,
        DateTime? dateFrom = null,
        DateTime? dateTo = null,
        int? expiringInDays = null,
        int maxRows = DefaultMaxRows,
        CancellationToken ct = default
    )
    {
        var boundedMax = Math.Clamp(maxRows, 1, DefaultMaxRows);
        var collected = new List<TenantSubscription>();
        var page = 1;

        while (collected.Count < boundedMax)
        {
            var batchSize = Math.Min(PageSize, boundedMax - collected.Count);
            var batch = await subscriptionRepo.GetCommercialSubscriptionsPagedAsync(
                statusFilter,
                typeFilter,
                editionFilter,
                dateFrom,
                dateTo,
                expiringInDays,
                page,
                batchSize,
                ct
            );

            if (batch.Count == 0)
            {
                break;
            }

            collected.AddRange(batch);
            if (batch.Count < batchSize)
            {
                break;
            }

            page++;
        }

        // Defensive in-memory filter for any test doubles or unpushed edge cases
        var internalIds = await tenantInfoResolver.GetInternalTenantIdsAsync(ct);
        var filteredList = ApplyFilters(
            collected,
            internalIds,
            statusFilter,
            typeFilter,
            editionFilter,
            dateFrom,
            dateTo,
            expiringInDays
        );

        return await BuildFromSubscriptionsAsync(
            filteredList,
            tenantInfoResolver,
            exchangeService,
            currentUser,
            restrictedFieldsResolver,
            statusFilter,
            typeFilter,
            editionFilter,
            displayCurrency,
            dateFrom,
            dateTo,
            expiringInDays,
            ct
        );
    }

    /// <summary>
    /// Queries subscriptions scoped to a single verified non-internal tenant (bounded to <paramref name="maxRows"/>)
    /// and returns a fully computed, FLS-redacted <see cref="SubscriptionExportData"/> payload.
    /// </summary>
    public static async Task<SubscriptionExportData> BuildForTenantAsync(
        Guid tenantId,
        ISubscriptionRepository subscriptionRepo,
        ITenantInfoResolver tenantInfoResolver,
        ICurrencyExchangeService exchangeService,
        ICurrentUser currentUser,
        IRestrictedFieldsResolver? restrictedFieldsResolver,
        string? statusFilter = null,
        string? typeFilter = null,
        string? editionFilter = null,
        string? displayCurrency = null,
        DateTime? dateFrom = null,
        DateTime? dateTo = null,
        int? expiringInDays = null,
        int maxRows = DefaultMaxRows,
        CancellationToken ct = default
    )
    {
        var boundedMax = Math.Clamp(maxRows, 1, DefaultMaxRows);
        var tenantSubs = await subscriptionRepo.GetAllForTenantAsync(tenantId, ct);
        var internalIds = await tenantInfoResolver.GetInternalTenantIdsAsync(ct);
        var filteredList = ApplyFilters(
                tenantSubs,
                internalIds,
                statusFilter,
                typeFilter,
                editionFilter,
                dateFrom,
                dateTo,
                expiringInDays
            )
            .Take(boundedMax)
            .ToList();

        return await BuildFromSubscriptionsAsync(
            filteredList,
            tenantInfoResolver,
            exchangeService,
            currentUser,
            restrictedFieldsResolver,
            statusFilter,
            typeFilter,
            editionFilter,
            displayCurrency,
            dateFrom,
            dateTo,
            expiringInDays,
            ct
        );
    }

    private static List<TenantSubscription> ApplyFilters(
        IEnumerable<TenantSubscription> subscriptions,
        IReadOnlySet<Guid> internalIds,
        string? statusFilter,
        string? typeFilter,
        string? editionFilter,
        DateTime? dateFrom,
        DateTime? dateTo,
        int? expiringInDays
    )
    {
        var filtered = subscriptions.Where(s =>
            s.Edition?.Scope != EditionScope.Internal && !internalIds.Contains(s.TenantId)
        );

        if (
            !string.IsNullOrWhiteSpace(statusFilter)
            && !statusFilter.Equals("all", StringComparison.OrdinalIgnoreCase)
        )
        {
            filtered = filtered.Where(s =>
                s.Status.ToString().Equals(statusFilter.Trim(), StringComparison.OrdinalIgnoreCase)
            );
        }

        if (
            !string.IsNullOrWhiteSpace(typeFilter)
            && !typeFilter.Equals("all", StringComparison.OrdinalIgnoreCase)
        )
        {
            filtered = filtered.Where(s =>
                s.Type.ToString().Equals(typeFilter.Trim(), StringComparison.OrdinalIgnoreCase)
            );
        }

        if (
            !string.IsNullOrWhiteSpace(editionFilter)
            && !editionFilter.Equals("all", StringComparison.OrdinalIgnoreCase)
        )
        {
            filtered = filtered.Where(s =>
                s.Edition != null
                && s.Edition.Name.Equals(editionFilter.Trim(), StringComparison.OrdinalIgnoreCase)
            );
        }

        if (dateFrom.HasValue)
        {
            var from = dateFrom.Value.Date;
            filtered = filtered.Where(s => s.CreatedAt >= from);
        }

        if (dateTo.HasValue)
        {
            var to = dateTo.Value.Date.AddDays(1);
            filtered = filtered.Where(s => s.CreatedAt < to);
        }

        if (expiringInDays is > 0)
        {
            var now = DateTime.UtcNow;
            var cutoff = now.AddDays(expiringInDays.Value);
            filtered = filtered.Where(s =>
                s.EndDate.HasValue && s.EndDate.Value >= now && s.EndDate.Value <= cutoff
            );
        }

        return filtered.ToList();
    }

    private static async Task<SubscriptionExportData> BuildFromSubscriptionsAsync(
        IReadOnlyList<TenantSubscription> filteredList,
        ITenantInfoResolver tenantInfoResolver,
        ICurrencyExchangeService exchangeService,
        ICurrentUser currentUser,
        IRestrictedFieldsResolver? restrictedFieldsResolver,
        string? statusFilter,
        string? typeFilter,
        string? editionFilter,
        string? rawDisplayCurrency,
        DateTime? dateFrom,
        DateTime? dateTo,
        int? expiringInDays,
        CancellationToken ct
    )
    {
        var tenantIds = filteredList.Select(s => s.TenantId).Distinct().ToList();
        var tenantInfoMap =
            tenantIds.Count > 0
                ? await tenantInfoResolver.GetByIdsAsync(tenantIds, ct)
                : new Dictionary<Guid, TenantBasicInfo>();
        var tenantNameMap = tenantInfoMap.ToDictionary(kvp => kvp.Key, kvp => kvp.Value.Name);

        var now = DateTime.UtcNow;
        var rows = filteredList
            .Select(
                (s, idx) =>
                    new SubscriptionExportRow(
                        Index: idx + 1,
                        TenantName: tenantNameMap.GetValueOrDefault(s.TenantId, "Unknown"),
                        EditionName: s.Edition?.Name ?? "Unknown",
                        Status: s.Status.ToString(),
                        Type: s.Type.ToString(),
                        Currency: s.Currency.ToString(),
                        TotalAmount: s.TotalAmount,
                        TotalAmountUsd: s.TotalAmountUsd,
                        ExchangeRateToUsd: s.ExchangeRateToUsd,
                        BaseAmount: s.BaseAmount,
                        AdjustmentAmount: s.AdjustmentAmount,
                        PromotionName: s.AppliedPromotionName,
                        PromotionDiscount: s.PromotionDiscount,
                        StartDate: s.StartDate,
                        EndDate: s.EndDate,
                        IsDowngraded: s.DowngradedFromEditionId != null,
                        ExpiryBehavior: s.ExpiryBehavior.ToString(),
                        CreatedAt: s.CreatedAt,
                        DaysUntilExpiry: s.EndDate.HasValue
                            ? (int)Math.Ceiling((s.EndDate.Value - now).TotalDays)
                            : null,
                        RefundType: s.RefundType.ToString(),
                        RefundAmount: s.RefundAmount > 0 ? s.RefundAmount : null,
                        RefundedAt: s.RefundedAt
                    )
            )
            .ToList();

        Currency? displayCurrency = null;
        if (
            !string.IsNullOrWhiteSpace(rawDisplayCurrency)
            && Enum.TryParse<Currency>(
                rawDisplayCurrency.Trim(),
                ignoreCase: true,
                out var parsedCurrency
            )
            && Enum.IsDefined(parsedCurrency)
            && parsedCurrency != Currency.USD
        )
        {
            displayCurrency = parsedCurrency;
            var usdToDisplayRate = await exchangeService.GetExchangeRateAsync(
                Currency.USD,
                parsedCurrency
            );

            rows = rows.Select(
                    (r, idx) =>
                    {
                        var original = filteredList[idx];
                        var convertedTotal = Math.Round(
                            original.TotalAmountUsd * usdToDisplayRate,
                            2
                        );
                        var convertedBase =
                            original.TotalAmount > 0
                                ? Math.Round(
                                    original.BaseAmount / original.TotalAmount * convertedTotal,
                                    2
                                )
                                : 0m;
                        var convertedAdj = convertedTotal - convertedBase;
                        return r with
                        {
                            Currency = parsedCurrency.ToString(),
                            TotalAmount = convertedTotal,
                            TotalAmountUsd = convertedTotal,
                            BaseAmount = convertedBase,
                            AdjustmentAmount = convertedAdj,
                        };
                    }
                )
                .ToList();
        }

        static decimal CalcMrr(SubscriptionExportRow r) =>
            r.Type switch
            {
                "Lifetime" => 0m,
                "Yearly" => r.TotalAmountUsd / 12m,
                _ => r.TotalAmountUsd,
            };

        var activeCount = rows.Count(r => r.Status == "Active");
        var trialingCount = rows.Count(r => r.Status == "Trialing");
        var suspendedCount = rows.Count(r => r.Status == "Suspended");
        var canceledCount = rows.Count(r => r.Status == "Canceled");
        var totalMrr = rows.Where(r => r.Status == "Active").Sum(CalcMrr);
        var totalRevenue = rows.Sum(r => r.TotalAmountUsd);
        var totalRefunded = rows.Sum(r =>
        {
            if (!r.RefundAmount.HasValue || r.RefundAmount.Value == 0m)
            {
                return 0m;
            }

            var rate =
                r.ExchangeRateToUsd > 0m
                    ? r.ExchangeRateToUsd
                    : (r.TotalAmount > 0m ? (r.TotalAmountUsd / r.TotalAmount) : 1m);
            return Math.Round(r.RefundAmount.Value * rate, 2);
        });
        var netRevenue = totalRevenue - totalRefunded;

        var statusDist = rows.GroupBy(r => r.Status)
            .Select(g => new StatusDistribution(
                g.Key,
                g.Count(),
                rows.Count > 0 ? Math.Round(g.Count() * 100.0 / rows.Count, 1) : 0.0
            ))
            .OrderByDescending(d => d.Count)
            .ToList();

        var typeDist = rows.GroupBy(r => r.Type)
            .Select(g => new TypeDistribution(
                g.Key,
                g.Count(),
                rows.Count > 0 ? Math.Round(g.Count() * 100.0 / rows.Count, 1) : 0.0
            ))
            .OrderByDescending(d => d.Count)
            .ToList();

        var currencyDist = rows.GroupBy(r => r.Currency)
            .Select(g => new CurrencyDistribution(g.Key, g.Count(), g.Sum(r => r.TotalAmount)))
            .OrderByDescending(d => d.Count)
            .ToList();

        var editionDist = rows.GroupBy(r => r.EditionName)
            .Select(g => new EditionDistribution(g.Key, g.Count(), g.Sum(r => r.TotalAmountUsd)))
            .OrderByDescending(d => d.TotalRevenue)
            .ToList();

        var exportData = new SubscriptionExportData
        {
            FilterStatus = SanitizeLineBreaks(statusFilter),
            FilterType = SanitizeLineBreaks(typeFilter),
            FilterEdition = SanitizeLineBreaks(editionFilter),
            DisplayCurrency = displayCurrency?.ToString() ?? "USD",
            FilterDateFrom = dateFrom,
            FilterDateTo = dateTo,
            FilterExpiringInDays = expiringInDays,
            GeneratedAt = now,
            GeneratedBy = SanitizeLineBreaks(currentUser.Username),
            Rows = rows,
            TotalSubscriptions = rows.Count,
            ActiveCount = activeCount,
            TrialingCount = trialingCount,
            SuspendedCount = suspendedCount,
            CanceledCount = canceledCount,
            TotalMRR = totalMrr,
            TotalRevenue = totalRevenue,
            TotalRefunded = totalRefunded,
            NetRevenue = netRevenue,
            StatusDistribution = statusDist,
            TypeDistribution = typeDist,
            CurrencyDistribution = currencyDist,
            EditionDistribution = editionDist,
        };

        var restrictedFields = await SubscriptionExportRedactionHelper.ResolveRestrictedFieldsAsync(
            restrictedFieldsResolver,
            currentUser,
            ct
        );
        return SubscriptionExportRedactionHelper.ScrubExport(exportData, restrictedFields);
    }

    private static string? SanitizeLineBreaks(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        return value
            .Replace("\r", " ", StringComparison.Ordinal)
            .Replace("\n", " ", StringComparison.Ordinal)
            .Replace("\u2028", " ", StringComparison.Ordinal)
            .Replace("\u2029", " ", StringComparison.Ordinal)
            .Replace("\u0085", " ", StringComparison.Ordinal)
            .Trim();
    }
}
