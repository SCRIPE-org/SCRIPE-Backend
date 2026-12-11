using Finance.Application.DTOs;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finance.Infrastructure.Persistence.Repositories;

public sealed partial class FinanceAnalyticsRepository
{
    public Task<IReadOnlyList<VenueMoneySummaryItem>> GetSummaryAsync(
        Guid tenantId,
        DateTime? dateFromUtc,
        DateTime? dateToUtc,
        string? currencyCode,
        Guid? resourceId,
        IReadOnlyCollection<Guid>? accessibleProfileIds,
        CancellationToken ct = default
    ) =>
        GetScopedSummaryAsync(
            tenantId,
            dateFromUtc,
            dateToUtc,
            currencyCode,
            resourceId,
            ToLegacyScopeFilter(accessibleProfileIds),
            ct
        );

    public async Task<IReadOnlyList<VenueMoneySummaryItem>> GetScopedSummaryAsync(
        Guid tenantId,
        DateTime? dateFromUtc,
        DateTime? dateToUtc,
        string? currencyCode,
        Guid? resourceId,
        FinanceScopeQueryFilter scope,
        CancellationToken ct = default
    )
    {
        var commercialByCurrency = await FetchScopedCommercialValueByCurrencyAsync(
            tenantId,
            dateFromUtc,
            dateToUtc,
            currencyCode,
            resourceId,
            scope,
            ct
        );

        // SQL-pushed GroupBy aggregation on open/outstanding receivables avoids loading
        // unbounded all-time settled invoices into RAM.
        var outstandingByCurrency = await FetchScopedOutstandingByCurrencyAsync(
            tenantId,
            currencyCode,
            resourceId,
            scope,
            ct
        );

        var periodPayQuery = BuildScopedPaymentsQuery(
            tenantId,
            dateFromUtc,
            dateToUtc,
            currencyCode,
            resourceId,
            scope
        );

        var todayStart = DateTime.UtcNow.Date;
        var todayEnd = todayStart.AddDays(1);
        var todayPayQuery = BuildScopedPaymentsQuery(
                tenantId,
                dateFromUtc: null,
                dateToUtc: null,
                currencyCode,
                resourceId,
                scope
            )
            .Where(e => e.RecordedAtUtc >= todayStart && e.RecordedAtUtc < todayEnd);

        var paymentAggregates = await periodPayQuery
            .GroupBy(e => e.CurrencyCode)
            .Select(g => new
            {
                CurrencyCode = g.Key,
                Collected = g.Sum(e => e.AllocatedAmount > 0m ? e.AllocatedAmount : e.Amount),
                PaymentCount = g.Count(),
                UnallocatedCount = g.Sum(e => e.Amount - e.AllocatedAmount > 0m ? 1 : 0),
                UnallocatedSum = g.Sum(e =>
                    e.Amount - e.AllocatedAmount > 0m ? e.Amount - e.AllocatedAmount : 0m
                ),
            })
            .ToListAsync(ct);

        var paymentByCurrency = paymentAggregates.ToDictionary(
            x => x.CurrencyCode,
            x => new CurrencyPaymentAggregate(
                x.Collected,
                x.PaymentCount,
                x.UnallocatedCount,
                x.UnallocatedSum
            ),
            StringComparer.Ordinal
        );

        var todayByCurrency = (
            await todayPayQuery
                .GroupBy(e => e.CurrencyCode)
                .Select(g => new { CurrencyCode = g.Key, CollectedToday = g.Sum(e => e.Amount) })
                .ToListAsync(ct)
        ).ToDictionary(x => x.CurrencyCode, x => x.CollectedToday, StringComparer.Ordinal);

        var refundByCurrency = await FetchScopedRefundSummaryByCurrencyAsync(
            tenantId,
            dateFromUtc,
            dateToUtc,
            currencyCode,
            resourceId,
            scope,
            ct
        );

        var currencies = commercialByCurrency
            .Keys.Concat(paymentByCurrency.Keys)
            .Concat(outstandingByCurrency.Keys)
            .Concat(refundByCurrency.Keys)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (currencies.Count == 0)
            currencies.Add(!string.IsNullOrWhiteSpace(currencyCode) ? currencyCode : "EGP");

        var results = new List<VenueMoneySummaryItem>(currencies.Count);
        foreach (var curr in currencies)
        {
            var commercialValue = commercialByCurrency.GetValueOrDefault(curr);
            var outAgg = outstandingByCurrency.GetValueOrDefault(curr);
            var payAgg = paymentByCurrency.GetValueOrDefault(curr);
            var collectedToday = todayByCurrency.GetValueOrDefault(curr);
            var refunds = refundByCurrency.GetValueOrDefault(curr);

            var collected = payAgg?.Collected ?? 0m;
            var outstanding = outAgg?.Outstanding ?? 0m;
            var netCollected = Math.Max(collected - refunds, 0m);

            results.Add(
                new VenueMoneySummaryItem(
                    curr,
                    commercialValue,
                    collected,
                    collectedToday,
                    outstanding,
                    refunds,
                    netCollected,
                    outAgg?.Count ?? 0,
                    payAgg?.PaymentCount ?? 0,
                    payAgg?.UnallocatedCount ?? 0,
                    payAgg?.UnallocatedSum ?? 0m
                )
            );
        }

        return results;
    }

    public Task<IReadOnlyList<VenueMoneyTrendBucket>> GetTrendAsync(
        Guid tenantId,
        DateTime dateFromUtc,
        DateTime dateToUtc,
        string interval,
        string? currencyCode,
        Guid? resourceId,
        IReadOnlyCollection<Guid>? accessibleProfileIds,
        CancellationToken ct = default
    ) =>
        GetScopedTrendAsync(
            tenantId,
            dateFromUtc,
            dateToUtc,
            interval,
            currencyCode,
            resourceId,
            ToLegacyScopeFilter(accessibleProfileIds),
            ct
        );

    public async Task<IReadOnlyList<VenueMoneyTrendBucket>> GetScopedTrendAsync(
        Guid tenantId,
        DateTime dateFromUtc,
        DateTime dateToUtc,
        string interval,
        string? currencyCode,
        Guid? resourceId,
        FinanceScopeQueryFilter scope,
        CancellationToken ct = default
    )
    {
        var invData = await FetchScopedInvoicesAsync(
            tenantId,
            dateFromUtc,
            dateToUtc,
            currencyCode,
            resourceId,
            scope,
            requireResourceId: false,
            ct
        );

        var payData = await BuildScopedPaymentsQuery(
                tenantId,
                dateFromUtc,
                dateToUtc,
                currencyCode,
                resourceId,
                scope
            )
            .Select(e => new
            {
                e.RecordedAtUtc,
                Amount = e.AllocatedAmount > 0 ? e.AllocatedAmount : e.Amount,
                e.CurrencyCode,
            })
            .ToListAsync(ct);

        var refData = await FetchScopedRefundsAsync(
            tenantId,
            dateFromUtc,
            dateToUtc,
            currencyCode,
            resourceId,
            scope,
            ct
        );

        var curr = currencyCode
            ?? invData.FirstOrDefault()?.CurrencyCode
            ?? payData.FirstOrDefault()?.CurrencyCode
            ?? "EGP";
        var buckets = new List<VenueMoneyTrendBucket>();

        if (interval == "hour")
        {
            for (var h = 0; h < 24; h++)
            {
                var label = $"{h:D2}:00";
                var bucketTime = dateFromUtc.Date.AddHours(h);
                var commVal = invData
                    .Where(x => x.IssuedAtUtc.Hour == h)
                    .Sum(x => Math.Max(x.EffectiveTotal, 0m));
                var coll = payData.Where(x => x.RecordedAtUtc.Hour == h).Sum(x => x.Amount);
                var refunds = refData.Where(x => x.RefundedAtUtc.Hour == h).Sum(x => x.Amount);
                buckets.Add(
                    new VenueMoneyTrendBucket(
                        label,
                        bucketTime,
                        commVal,
                        coll,
                        refunds,
                        Math.Max(coll - refunds, 0m),
                        curr
                    )
                );
            }
        }
        else
        {
            var curDate = dateFromUtc.Date;
            var endDate = dateToUtc.Date;
            while (curDate <= endDate)
            {
                var d = curDate;
                var label = d.ToString("yyyy-MM-dd");
                var commVal = invData
                    .Where(x => x.IssuedAtUtc.Date == d)
                    .Sum(x => Math.Max(x.EffectiveTotal, 0m));
                var coll = payData.Where(x => x.RecordedAtUtc.Date == d).Sum(x => x.Amount);
                var refunds = refData.Where(x => x.RefundedAtUtc.Date == d).Sum(x => x.Amount);
                buckets.Add(
                    new VenueMoneyTrendBucket(
                        label,
                        d,
                        commVal,
                        coll,
                        refunds,
                        Math.Max(coll - refunds, 0m),
                        curr
                    )
                );
                curDate = curDate.AddDays(1);
            }
        }

        return buckets;
    }
}
