// FILE-EXCEPTION: file length
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DTOs;
using Core.Application.Localization;
using Core.Domain.Enums;
using Entitlements.Application.Abstractions;
using Entitlements.Application.DTOs;
using Entitlements.Application.Queries.Subscriptions.ExportSubscriptions;
using Entitlements.Application.Services;
using Entitlements.Domain.Enums;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Subscriptions.ExportSubscriptions;

/// <summary>
/// Handler for ExportSubscriptionsQuery — builds export data and delegates to ISubscriptionExportService.
/// Supports comprehensive filters: status, type, edition, date range, expiring-soon.
/// </summary>
public sealed class ExportSubscriptionsQueryHandler
    : IRequestHandler<ExportSubscriptionsQuery, Result<ExportResult>>
{
    private readonly ISubscriptionRepository _subscriptionRepo;
    private readonly ITenantInfoResolver _tenantInfoResolver;
    private readonly ISubscriptionExportService _exportService;
    private readonly ICurrentUser _currentUser;
    private readonly ICurrencyExchangeService _exchangeService;
    private readonly IRestrictedFieldsResolver? _restrictedFieldsResolver;

    public ExportSubscriptionsQueryHandler(
        ISubscriptionRepository subscriptionRepo,
        ITenantInfoResolver tenantInfoResolver,
        ISubscriptionExportService exportService,
        ICurrentUser currentUser,
        ICurrencyExchangeService exchangeService,
        IRestrictedFieldsResolver? restrictedFieldsResolver = null
    )
    {
        _subscriptionRepo = subscriptionRepo;
        _tenantInfoResolver = tenantInfoResolver;
        _exportService = exportService;
        _currentUser = currentUser;
        _exchangeService = exchangeService;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<ExportResult>> Handle(
        ExportSubscriptionsQuery request,
        CancellationToken ct
    )
    {
        if (!_currentUser.IsAuthenticated)
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "Authentication is required.");

        if (
            _currentUser.ClaimTenantId.HasValue
            || _currentUser.EffectiveTenantId.HasValue
            || _currentUser.IsMembershipContext
            || (
                !_currentUser.IsSystemProtectedAdmin
                && !_currentUser.HasPermission("subscriptions.view")
            )
        )
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Exporting all tenant subscriptions requires a platform-scoped administrator context."
            );
        }

        var format = (request.Format ?? "excel").ToLowerInvariant();
        if (format is not ("csv" or "excel" or "pdf"))
            return Result.Failure<ExportResult>(
                Error.Validation("Export.InvalidFormat", "Format must be 'csv', 'excel', or 'pdf'.")
            );

        // Fetch commercial subscriptions (excluding internal editions and internal platform tenants)
        var internalIds = await _tenantInfoResolver.GetInternalTenantIdsAsync(ct);
        var subscriptions = await _subscriptionRepo.GetAllSubscriptionsAsync(ct);

        // ── Apply filters ────────────────────────────────────────
        var filtered = subscriptions.Where(s =>
            s.Edition?.Scope != EditionScope.Internal && !internalIds.Contains(s.TenantId)
        );

        // Status filter
        if (!string.IsNullOrWhiteSpace(request.StatusFilter) && request.StatusFilter != "all")
        {
            filtered = filtered.Where(s =>
                s.Status.ToString().Equals(request.StatusFilter, StringComparison.OrdinalIgnoreCase)
            );
        }

        // Type filter
        if (!string.IsNullOrWhiteSpace(request.TypeFilter) && request.TypeFilter != "all")
        {
            filtered = filtered.Where(s =>
                s.Type.ToString().Equals(request.TypeFilter, StringComparison.OrdinalIgnoreCase)
            );
        }

        // Edition filter
        if (!string.IsNullOrWhiteSpace(request.EditionFilter) && request.EditionFilter != "all")
        {
            filtered = filtered.Where(s =>
                s.Edition != null
                && s.Edition.Name.Equals(request.EditionFilter, StringComparison.OrdinalIgnoreCase)
            );
        }

        // Date range filter (by subscription creation date)
        if (request.DateFrom.HasValue)
        {
            var from = request.DateFrom.Value.Date;
            filtered = filtered.Where(s => s.CreatedAt >= from);
        }
        if (request.DateTo.HasValue)
        {
            var to = request.DateTo.Value.Date.AddDays(1); // inclusive end
            filtered = filtered.Where(s => s.CreatedAt < to);
        }

        // Expiring soon filter (subscriptions ending within N days from now)
        if (request.ExpiringInDays.HasValue && request.ExpiringInDays.Value > 0)
        {
            var now = DateTime.UtcNow;
            var cutoff = now.AddDays(request.ExpiringInDays.Value);
            filtered = filtered.Where(s =>
                s.EndDate.HasValue && s.EndDate.Value >= now && s.EndDate.Value <= cutoff
            );
        }

        var filteredList = filtered.ToList();

        // Batch-resolve tenant names
        var tenantIds = filteredList.Select(s => s.TenantId).Distinct().ToList();
        var tenantInfoMap = await _tenantInfoResolver.GetByIdsAsync(tenantIds, ct);
        var tenantNameMap = tenantInfoMap.ToDictionary(kvp => kvp.Key, kvp => kvp.Value.Name);

        var now2 = DateTime.UtcNow;

        // Build export rows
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
                            ? (int)Math.Ceiling((s.EndDate.Value - now2).TotalDays)
                            : null,
                        RefundType: s.RefundType.ToString(),
                        RefundAmount: s.RefundAmount > 0 ? s.RefundAmount : (decimal?)null,
                        RefundedAt: s.RefundedAt
                    )
            )
            .ToList();

        // ── Currency conversion when DisplayCurrency is specified ──
        Currency? displayCurrency = null;
        decimal usdToDisplayRate = 1m;
        if (
            !string.IsNullOrWhiteSpace(request.DisplayCurrency)
            && Enum.TryParse<Currency>(
                request.DisplayCurrency,
                ignoreCase: true,
                out var parsedCurrency
            )
            && parsedCurrency != Currency.USD
        )
        {
            displayCurrency = parsedCurrency;
            usdToDisplayRate = await _exchangeService.GetExchangeRateAsync(
                Currency.USD,
                parsedCurrency
            );

            // Convert all rows: USD → display currency with proportional base/adjustment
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
                                : 0;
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

        // Compute MRR helper
        static decimal CalcMrr(SubscriptionExportRow r)
        {
            if (r.Type == "Lifetime")
                return 0;
            if (r.Type == "Yearly")
                return r.TotalAmountUsd / 12;
            return r.TotalAmountUsd;
        }

        // Compute KPIs
        var activeCount = rows.Count(r => r.Status == "Active");
        var trialingCount = rows.Count(r => r.Status == "Trialing");
        var suspendedCount = rows.Count(r => r.Status == "Suspended");
        var canceledCount = rows.Count(r => r.Status == "Canceled");
        var totalMrr = rows.Where(r => r.Status == "Active").Sum(CalcMrr);
        // Total Revenue = ALL subscriptions (gross billing — total ever invoiced)
        // Cancel with No Refund: money stays in revenue
        // Cancel with Full Refund: money stays in gross, netRevenue decreases
        var totalRevenue = rows.Sum(r => r.TotalAmountUsd);
        // Refunds tracked across ALL subscriptions (converted to USD)
        var totalRefunded = rows.Sum(r =>
        {
            if (!r.RefundAmount.HasValue || r.RefundAmount.Value == 0)
                return 0m;
            var rate =
                r.ExchangeRateToUsd > 0
                    ? r.ExchangeRateToUsd
                    : (r.TotalAmount > 0 ? (r.TotalAmountUsd / r.TotalAmount) : 1m);
            return Math.Round(r.RefundAmount.Value * rate, 2);
        });
        var netRevenue = totalRevenue - totalRefunded;

        // Distributions
        var statusDist = rows.GroupBy(r => r.Status)
            .Select(g => new StatusDistribution(
                g.Key,
                g.Count(),
                rows.Count > 0 ? Math.Round(g.Count() * 100.0 / rows.Count, 1) : 0
            ))
            .OrderByDescending(d => d.Count)
            .ToList();

        var typeDist = rows.GroupBy(r => r.Type)
            .Select(g => new TypeDistribution(
                g.Key,
                g.Count(),
                rows.Count > 0 ? Math.Round(g.Count() * 100.0 / rows.Count, 1) : 0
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
            FilterStatus = request.StatusFilter,
            FilterType = request.TypeFilter,
            FilterEdition = request.EditionFilter,
            DisplayCurrency = displayCurrency?.ToString() ?? "USD",
            FilterDateFrom = request.DateFrom,
            FilterDateTo = request.DateTo,
            FilterExpiringInDays = request.ExpiringInDays,
            GeneratedAt = DateTime.UtcNow,
            GeneratedBy = _currentUser.Username,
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
            _restrictedFieldsResolver,
            _currentUser,
            ct
        );
        exportData = SubscriptionExportRedactionHelper.ScrubExport(exportData, restrictedFields);

        var timestamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
        return format switch
        {
            "excel" => new ExportResult(
                await _exportService.GenerateExcelAsync(exportData, ct),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"subscriptions-export-{timestamp}.xlsx"
            ),
            "pdf" => new ExportResult(
                await _exportService.GeneratePdfAsync(exportData, ct),
                "application/pdf",
                $"subscriptions-export-{timestamp}.pdf"
            ),
            _ => new ExportResult(
                await _exportService.GenerateCsvAsync(exportData, ct),
                "text/csv",
                $"subscriptions-export-{timestamp}.csv"
            ),
        };
    }
}
