using Finance.Application.Abstractions;
using Finance.Application.DTOs;
using Finance.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Finance.Infrastructure.Persistence.Repositories;

public sealed class FinanceAnalyticsRepository : IFinanceAnalyticsRepository
{
    private readonly FinanceDbContext _context;

    public FinanceAnalyticsRepository(FinanceDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<VenueMoneySummaryItem>> GetSummaryAsync(
        Guid tenantId,
        DateTime? dateFromUtc,
        DateTime? dateToUtc,
        string? currencyCode,
        Guid? resourceId,
        IReadOnlyCollection<Guid>? accessibleProfileIds,
        CancellationToken ct = default
    )
    {
        var invQuery = _context
            .CustomerInvoices.AsNoTracking()
            .Where(e => e.TenantId == tenantId && !e.IsDeleted);

        var payQuery = _context
            .RecordedPayments.AsNoTracking()
            .Where(e => e.TenantId == tenantId && !e.IsDeleted);

        var refQuery = _context
            .PaymentRefunds.AsNoTracking()
            .Where(e => e.TenantId == tenantId && !e.IsDeleted);

        if (accessibleProfileIds is not null)
        {
            invQuery = invQuery.Where(e =>
                !e.FacilityResourceProfileId.HasValue
                || accessibleProfileIds.Contains(e.FacilityResourceProfileId.Value)
            );
            payQuery = payQuery.Where(e =>
                !e.FacilityResourceProfileId.HasValue
                || accessibleProfileIds.Contains(e.FacilityResourceProfileId.Value)
            );
        }

        if (resourceId.HasValue)
        {
            invQuery = invQuery.Where(e => e.SchedulableResourceId == resourceId.Value);
            payQuery = payQuery.Where(e => e.SchedulableResourceId == resourceId.Value);
        }

        if (!string.IsNullOrWhiteSpace(currencyCode))
        {
            invQuery = invQuery.Where(e => e.CurrencyCode == currencyCode);
            payQuery = payQuery.Where(e => e.CurrencyCode == currencyCode);
            refQuery = refQuery.Where(e => e.CurrencyCode == currencyCode);
        }

        // Filter by period for period-based KPIs (Commercial Value, Collected, Refunds)
        var periodInvQuery = invQuery;
        if (dateFromUtc.HasValue)
            periodInvQuery = periodInvQuery.Where(e => e.IssuedAtUtc >= dateFromUtc.Value);
        if (dateToUtc.HasValue)
            periodInvQuery = periodInvQuery.Where(e => e.IssuedAtUtc <= dateToUtc.Value);

        var periodPayQuery = payQuery;
        if (dateFromUtc.HasValue)
            periodPayQuery = periodPayQuery.Where(e => e.RecordedAtUtc >= dateFromUtc.Value);
        if (dateToUtc.HasValue)
            periodPayQuery = periodPayQuery.Where(e => e.RecordedAtUtc <= dateToUtc.Value);

        var periodRefQuery = refQuery;
        if (dateFromUtc.HasValue)
            periodRefQuery = periodRefQuery.Where(e => e.RefundedAtUtc >= dateFromUtc.Value);
        if (dateToUtc.HasValue)
            periodRefQuery = periodRefQuery.Where(e => e.RefundedAtUtc <= dateToUtc.Value);

        var todayStart = DateTime.UtcNow.Date;
        var todayEnd = todayStart.AddDays(1);
        var todayPayQuery = payQuery.Where(e =>
            e.RecordedAtUtc >= todayStart && e.RecordedAtUtc < todayEnd
        );

        // Fetch projections to compute metrics safely in memory per currency
        var invoiceData = await periodInvQuery
            .Select(e => new
            {
                e.CurrencyCode,
                EffectiveTotal = e.TotalAmount + e.AdjustmentAmount,
                Outstanding = (e.TotalAmount + e.AdjustmentAmount) - e.PaidAmount,
                e.PaidAmount,
            })
            .ToListAsync(ct);

        var allOutstandingData = await invQuery
            .Where(e => (e.TotalAmount + e.AdjustmentAmount) - e.PaidAmount > 0)
            .Select(e => new
            {
                e.CurrencyCode,
                Outstanding = (e.TotalAmount + e.AdjustmentAmount) - e.PaidAmount,
            })
            .ToListAsync(ct);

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

        var refundData = await periodRefQuery
            .Select(e => new { e.CurrencyCode, e.Amount })
            .ToListAsync(ct);

        // Identify all currencies involved
        var currencies = invoiceData
            .Select(x => x.CurrencyCode)
            .Concat(paymentData.Select(x => x.CurrencyCode))
            .Concat(allOutstandingData.Select(x => x.CurrencyCode))
            .Concat(refundData.Select(x => x.CurrencyCode))
            .Distinct()
            .ToList();

        if (currencies.Count == 0 && !string.IsNullOrWhiteSpace(currencyCode))
        {
            currencies.Add(currencyCode);
        }
        else if (currencies.Count == 0)
        {
            currencies.Add("EGP");
        }

        var results = new List<VenueMoneySummaryItem>();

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

            var openReceivablesCount = curAllOut.Count;
            var paymentsCount = curPayments.Count;
            var unallocatedList = curPayments.Where(x => x.Unallocated > 0).ToList();
            var unallocatedCount = unallocatedList.Count;
            var unallocatedAmount = unallocatedList.Sum(x => x.Unallocated);

            results.Add(
                new VenueMoneySummaryItem(
                    curr,
                    commercialValue,
                    collected,
                    collectedToday,
                    outstanding,
                    refunds,
                    netCollected,
                    openReceivablesCount,
                    paymentsCount,
                    unallocatedCount,
                    unallocatedAmount
                )
            );
        }

        return results;
    }

    public async Task<IReadOnlyList<VenueMoneyTrendBucket>> GetTrendAsync(
        Guid tenantId,
        DateTime dateFromUtc,
        DateTime dateToUtc,
        string interval,
        string? currencyCode,
        Guid? resourceId,
        IReadOnlyCollection<Guid>? accessibleProfileIds,
        CancellationToken ct = default
    )
    {
        var invQuery = _context
            .CustomerInvoices.AsNoTracking()
            .Where(e =>
                e.TenantId == tenantId
                && !e.IsDeleted
                && e.IssuedAtUtc >= dateFromUtc
                && e.IssuedAtUtc <= dateToUtc
            );

        var payQuery = _context
            .RecordedPayments.AsNoTracking()
            .Where(e =>
                e.TenantId == tenantId
                && !e.IsDeleted
                && e.RecordedAtUtc >= dateFromUtc
                && e.RecordedAtUtc <= dateToUtc
            );

        var refQuery = _context
            .PaymentRefunds.AsNoTracking()
            .Where(e =>
                e.TenantId == tenantId
                && !e.IsDeleted
                && e.RefundedAtUtc >= dateFromUtc
                && e.RefundedAtUtc <= dateToUtc
            );

        if (accessibleProfileIds is not null)
        {
            invQuery = invQuery.Where(e =>
                !e.FacilityResourceProfileId.HasValue
                || accessibleProfileIds.Contains(e.FacilityResourceProfileId.Value)
            );
            payQuery = payQuery.Where(e =>
                !e.FacilityResourceProfileId.HasValue
                || accessibleProfileIds.Contains(e.FacilityResourceProfileId.Value)
            );
        }

        if (resourceId.HasValue)
        {
            invQuery = invQuery.Where(e => e.SchedulableResourceId == resourceId.Value);
            payQuery = payQuery.Where(e => e.SchedulableResourceId == resourceId.Value);
        }

        if (!string.IsNullOrWhiteSpace(currencyCode))
        {
            invQuery = invQuery.Where(e => e.CurrencyCode == currencyCode);
            payQuery = payQuery.Where(e => e.CurrencyCode == currencyCode);
            refQuery = refQuery.Where(e => e.CurrencyCode == currencyCode);
        }

        var invData = await invQuery
            .Select(e => new
            {
                e.IssuedAtUtc,
                EffectiveTotal = e.TotalAmount + e.AdjustmentAmount,
                e.CurrencyCode,
            })
            .ToListAsync(ct);

        var payData = await payQuery
            .Select(e => new
            {
                e.RecordedAtUtc,
                Amount = e.AllocatedAmount > 0 ? e.AllocatedAmount : e.Amount,
                e.CurrencyCode,
            })
            .ToListAsync(ct);

        var refData = await refQuery
            .Select(e => new
            {
                e.RefundedAtUtc,
                e.Amount,
                e.CurrencyCode,
            })
            .ToListAsync(ct);

        var curr =
            currencyCode
            ?? invData.FirstOrDefault()?.CurrencyCode
            ?? payData.FirstOrDefault()?.CurrencyCode
            ?? "EGP";
        var isHourly = interval == "hour";
        var buckets = new List<VenueMoneyTrendBucket>();

        if (isHourly)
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

    public async Task<IReadOnlyList<VenueMoneyResourcePerformance>> GetByResourceAsync(
        Guid tenantId,
        DateTime? dateFromUtc,
        DateTime? dateToUtc,
        string? currencyCode,
        IReadOnlyCollection<Guid>? accessibleProfileIds,
        CancellationToken ct = default
    )
    {
        var invQuery = _context
            .CustomerInvoices.AsNoTracking()
            .Where(e => e.TenantId == tenantId && !e.IsDeleted && e.SchedulableResourceId.HasValue);

        var payQuery = _context
            .RecordedPayments.AsNoTracking()
            .Where(e => e.TenantId == tenantId && !e.IsDeleted && e.SchedulableResourceId.HasValue);

        if (accessibleProfileIds is not null)
        {
            invQuery = invQuery.Where(e =>
                !e.FacilityResourceProfileId.HasValue
                || accessibleProfileIds.Contains(e.FacilityResourceProfileId.Value)
            );
            payQuery = payQuery.Where(e =>
                !e.FacilityResourceProfileId.HasValue
                || accessibleProfileIds.Contains(e.FacilityResourceProfileId.Value)
            );
        }

        if (dateFromUtc.HasValue)
        {
            invQuery = invQuery.Where(e => e.IssuedAtUtc >= dateFromUtc.Value);
            payQuery = payQuery.Where(e => e.RecordedAtUtc >= dateFromUtc.Value);
        }

        if (dateToUtc.HasValue)
        {
            invQuery = invQuery.Where(e => e.IssuedAtUtc <= dateToUtc.Value);
            payQuery = payQuery.Where(e => e.RecordedAtUtc <= dateToUtc.Value);
        }

        if (!string.IsNullOrWhiteSpace(currencyCode))
        {
            invQuery = invQuery.Where(e => e.CurrencyCode == currencyCode);
            payQuery = payQuery.Where(e => e.CurrencyCode == currencyCode);
        }

        var invData = await invQuery
            .Select(e => new
            {
                ResourceId = e.SchedulableResourceId!.Value,
                EffectiveTotal = e.TotalAmount + e.AdjustmentAmount,
                Outstanding = (e.TotalAmount + e.AdjustmentAmount) - e.PaidAmount,
                e.CurrencyCode,
            })
            .ToListAsync(ct);

        var payData = await payQuery
            .Select(e => new
            {
                ResourceId = e.SchedulableResourceId!.Value,
                Amount = e.AllocatedAmount > 0 ? e.AllocatedAmount : e.Amount,
                e.CurrencyCode,
            })
            .ToListAsync(ct);

        var resourceIds = invData
            .Select(x => x.ResourceId)
            .Concat(payData.Select(x => x.ResourceId))
            .Distinct()
            .ToList();

        var curr =
            currencyCode
            ?? invData.FirstOrDefault()?.CurrencyCode
            ?? payData.FirstOrDefault()?.CurrencyCode
            ?? "EGP";
        var results = new List<VenueMoneyResourcePerformance>();

        foreach (var rId in resourceIds)
        {
            var rInvs = invData.Where(x => x.ResourceId == rId).ToList();
            var rPays = payData.Where(x => x.ResourceId == rId).ToList();

            var commVal = rInvs.Sum(x => Math.Max(x.EffectiveTotal, 0m));
            var coll = rPays.Sum(x => x.Amount);
            var outst = rInvs.Sum(x => Math.Max(x.Outstanding, 0m));

            results.Add(
                new VenueMoneyResourcePerformance(
                    rId.ToString(),
                    commVal,
                    coll,
                    outst,
                    rInvs.Count,
                    rPays.Count,
                    curr
                )
            );
        }

        return results.OrderByDescending(r => r.CommercialValue).ToList();
    }

    public async Task<IReadOnlyList<VenueMoneyTimeOfDayBucket>> GetByTimeOfDayAsync(
        Guid tenantId,
        DateTime? dateFromUtc,
        DateTime? dateToUtc,
        string? currencyCode,
        Guid? resourceId,
        IReadOnlyCollection<Guid>? accessibleProfileIds,
        CancellationToken ct = default
    )
    {
        var invQuery = _context
            .CustomerInvoices.AsNoTracking()
            .Where(e => e.TenantId == tenantId && !e.IsDeleted);

        if (accessibleProfileIds is not null)
        {
            invQuery = invQuery.Where(e =>
                !e.FacilityResourceProfileId.HasValue
                || accessibleProfileIds.Contains(e.FacilityResourceProfileId.Value)
            );
        }

        if (resourceId.HasValue)
        {
            invQuery = invQuery.Where(e => e.SchedulableResourceId == resourceId.Value);
        }

        if (dateFromUtc.HasValue)
            invQuery = invQuery.Where(e => e.IssuedAtUtc >= dateFromUtc.Value);
        if (dateToUtc.HasValue)
            invQuery = invQuery.Where(e => e.IssuedAtUtc <= dateToUtc.Value);
        if (!string.IsNullOrWhiteSpace(currencyCode))
            invQuery = invQuery.Where(e => e.CurrencyCode == currencyCode);

        var invData = await invQuery
            .Select(e => new
            {
                e.IssuedAtUtc,
                EffectiveTotal = e.TotalAmount + e.AdjustmentAmount,
                e.CurrencyCode,
            })
            .ToListAsync(ct);

        var curr = currencyCode ?? invData.FirstOrDefault()?.CurrencyCode ?? "EGP";
        var windows = new (int Start, int End, string Label)[]
        {
            (8, 10, "08:00 - 10:00"),
            (10, 12, "10:00 - 12:00"),
            (12, 14, "12:00 - 14:00"),
            (14, 16, "14:00 - 16:00"),
            (16, 18, "16:00 - 18:00"),
            (18, 20, "18:00 - 20:00"),
            (20, 22, "20:00 - 22:00"),
            (22, 24, "22:00 - 00:00"),
            (0, 8, "00:00 - 08:00"),
        };

        var buckets = new List<VenueMoneyTimeOfDayBucket>();
        foreach (var w in windows)
        {
            var matching = invData
                .Where(x =>
                {
                    var h = x.IssuedAtUtc.Hour;
                    return w.Start <= w.End
                        ? (h >= w.Start && h < w.End)
                        : (h >= w.Start || h < w.End);
                })
                .ToList();

            var commVal = matching.Sum(x => Math.Max(x.EffectiveTotal, 0m));
            buckets.Add(
                new VenueMoneyTimeOfDayBucket(
                    w.Label,
                    w.Start,
                    w.End,
                    commVal,
                    matching.Count,
                    curr
                )
            );
        }

        return buckets;
    }

    public async Task<IReadOnlyList<VenueMoneyPaymentMethodItem>> GetPaymentMethodsAsync(
        Guid tenantId,
        DateTime? dateFromUtc,
        DateTime? dateToUtc,
        string? currencyCode,
        Guid? resourceId,
        IReadOnlyCollection<Guid>? accessibleProfileIds,
        CancellationToken ct = default
    )
    {
        var payQuery = _context
            .RecordedPayments.AsNoTracking()
            .Where(e => e.TenantId == tenantId && !e.IsDeleted);

        if (accessibleProfileIds is not null)
        {
            payQuery = payQuery.Where(e =>
                !e.FacilityResourceProfileId.HasValue
                || accessibleProfileIds.Contains(e.FacilityResourceProfileId.Value)
            );
        }

        if (resourceId.HasValue)
        {
            payQuery = payQuery.Where(e => e.SchedulableResourceId == resourceId.Value);
        }

        if (dateFromUtc.HasValue)
            payQuery = payQuery.Where(e => e.RecordedAtUtc >= dateFromUtc.Value);
        if (dateToUtc.HasValue)
            payQuery = payQuery.Where(e => e.RecordedAtUtc <= dateToUtc.Value);
        if (!string.IsNullOrWhiteSpace(currencyCode))
            payQuery = payQuery.Where(e => e.CurrencyCode == currencyCode);

        var payData = await payQuery
            .Select(e => new
            {
                e.Method,
                Amount = e.AllocatedAmount > 0 ? e.AllocatedAmount : e.Amount,
                e.CurrencyCode,
            })
            .ToListAsync(ct);

        var curr = currencyCode ?? payData.FirstOrDefault()?.CurrencyCode ?? "EGP";
        var totalAmount = payData.Sum(x => x.Amount);

        var grouped = payData.GroupBy(x => x.Method).ToList();
        var items = new List<VenueMoneyPaymentMethodItem>();

        foreach (var grp in grouped)
        {
            var grpAmount = grp.Sum(x => x.Amount);
            var percentage = totalAmount > 0 ? Math.Round((grpAmount / totalAmount) * 100m, 1) : 0m;
            items.Add(
                new VenueMoneyPaymentMethodItem(
                    grp.Key.ToString(),
                    grpAmount,
                    grp.Count(),
                    percentage,
                    curr
                )
            );
        }

        // Include any 0-value standard methods if no payments exist
        if (items.Count == 0)
        {
            items.Add(new VenueMoneyPaymentMethodItem("Cash", 0m, 0, 0m, curr));
            items.Add(new VenueMoneyPaymentMethodItem("Card", 0m, 0, 0m, curr));
        }

        return items.OrderByDescending(x => x.Amount).ToList();
    }
}
