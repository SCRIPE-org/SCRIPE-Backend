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
        var invoiceData = await FetchScopedInvoicesAsync(
            tenantId,
            dateFromUtc,
            dateToUtc,
            currencyCode,
            resourceId,
            scope,
            requireResourceId: false,
            ct
        );

        var allInvoices = await FetchScopedInvoicesAsync(
            tenantId,
            dateFromUtc: null,
            dateToUtc: null,
            currencyCode,
            resourceId,
            scope,
            requireResourceId: false,
            ct
        );
        var allOutstandingData = allInvoices.Where(e => e.Outstanding > 0m).ToList();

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

        var paymentData = await periodPayQuery
            .Select(e => new
            {
                e.CurrencyCode,
                e.Amount,
                e.AllocatedAmount,
                Unallocated = e.Amount - e.AllocatedAmount,
            })
            .ToListAsync(ct);

        var todayPaymentData = await todayPayQuery
            .Select(e => new { e.CurrencyCode, e.Amount })
            .ToListAsync(ct);

        var refundData = await FetchScopedRefundsAsync(
            tenantId,
            dateFromUtc,
            dateToUtc,
            currencyCode,
            resourceId,
            scope,
            ct
        );

        var currencies = invoiceData
            .Select(x => x.CurrencyCode)
            .Concat(paymentData.Select(x => x.CurrencyCode))
            .Concat(allOutstandingData.Select(x => x.CurrencyCode))
            .Concat(refundData.Select(x => x.CurrencyCode))
            .Distinct()
            .ToList();

        if (currencies.Count == 0)
            currencies.Add(!string.IsNullOrWhiteSpace(currencyCode) ? currencyCode : "EGP");

        var results = new List<VenueMoneySummaryItem>(currencies.Count);
        foreach (var curr in currencies)
        {
            var curInvoices = invoiceData.Where(x => x.CurrencyCode == curr).ToList();
            var curAllOut = allOutstandingData.Where(x => x.CurrencyCode == curr).ToList();
            var curPayments = paymentData.Where(x => x.CurrencyCode == curr).ToList();
            var curToday = todayPaymentData.Where(x => x.CurrencyCode == curr).ToList();
            var curRefunds = refundData.Where(x => x.CurrencyCode == curr).ToList();

            var commercialValue = curInvoices.Sum(x => Math.Max(x.EffectiveTotal, 0m));
            var collected = curPayments.Sum(x =>
                x.AllocatedAmount > 0 ? x.AllocatedAmount : x.Amount
            );
            var collectedToday = curToday.Sum(x => x.Amount);
            var outstanding = curAllOut.Sum(x => Math.Max(x.Outstanding, 0m));
            var refunds = curRefunds.Sum(x => x.Amount);
            var netCollected = Math.Max(collected - refunds, 0m);

            var unallocatedList = curPayments.Where(x => x.Unallocated > 0).ToList();
            results.Add(
                new VenueMoneySummaryItem(
                    curr,
                    commercialValue,
                    collected,
                    collectedToday,
                    outstanding,
                    refunds,
                    netCollected,
                    curAllOut.Count,
                    curPayments.Count,
                    unallocatedList.Count,
                    unallocatedList.Sum(x => x.Unallocated)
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
