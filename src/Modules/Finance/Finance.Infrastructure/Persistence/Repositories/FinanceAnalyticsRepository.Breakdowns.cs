using Finance.Application.DTOs;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finance.Infrastructure.Persistence.Repositories;

public sealed partial class FinanceAnalyticsRepository
{
    public Task<IReadOnlyList<VenueMoneyResourcePerformance>> GetByResourceAsync(
        Guid tenantId,
        DateTime? dateFromUtc,
        DateTime? dateToUtc,
        string? currencyCode,
        IReadOnlyCollection<Guid>? accessibleProfileIds,
        CancellationToken ct = default
    ) =>
        GetScopedByResourceAsync(
            tenantId,
            dateFromUtc,
            dateToUtc,
            currencyCode,
            ToLegacyScopeFilter(accessibleProfileIds),
            ct
        );

    public async Task<IReadOnlyList<VenueMoneyResourcePerformance>> GetScopedByResourceAsync(
        Guid tenantId,
        DateTime? dateFromUtc,
        DateTime? dateToUtc,
        string? currencyCode,
        FinanceScopeQueryFilter scope,
        CancellationToken ct = default
    )
    {
        var invData = (
            await FetchScopedInvoicesAsync(
                tenantId,
                dateFromUtc,
                dateToUtc,
                currencyCode,
                resourceId: null,
                scope,
                requireResourceId: true,
                ct
            )
        )
            .Where(x => x.ResourceId.HasValue)
            .ToList();

        var payData = await BuildScopedPaymentsQuery(
                tenantId,
                dateFromUtc,
                dateToUtc,
                currencyCode,
                resourceId: null,
                scope,
                requireResourceId: true
            )
            .Select(e => new
            {
                ResourceId = e.SchedulableResourceId!.Value,
                Amount = e.AllocatedAmount > 0 ? e.AllocatedAmount : e.Amount,
                e.CurrencyCode,
            })
            .ToListAsync(ct);

        var resourceIds = invData
            .Select(x => x.ResourceId!.Value)
            .Concat(payData.Select(x => x.ResourceId))
            .Distinct()
            .ToList();

        var curr = currencyCode
            ?? invData.FirstOrDefault()?.CurrencyCode
            ?? payData.FirstOrDefault()?.CurrencyCode
            ?? "EGP";
        var results = new List<VenueMoneyResourcePerformance>(resourceIds.Count);

        foreach (var rId in resourceIds)
        {
            var rInvs = invData.Where(x => x.ResourceId == rId).ToList();
            var rPays = payData.Where(x => x.ResourceId == rId).ToList();

            results.Add(
                new VenueMoneyResourcePerformance(
                    rId.ToString(),
                    rInvs.Sum(x => Math.Max(x.EffectiveTotal, 0m)),
                    rPays.Sum(x => x.Amount),
                    rInvs.Sum(x => Math.Max(x.Outstanding, 0m)),
                    rInvs.Count,
                    rPays.Count,
                    curr
                )
            );
        }

        return results.OrderByDescending(r => r.CommercialValue).ToList();
    }

    public Task<IReadOnlyList<VenueMoneyTimeOfDayBucket>> GetByTimeOfDayAsync(
        Guid tenantId,
        DateTime? dateFromUtc,
        DateTime? dateToUtc,
        string? currencyCode,
        Guid? resourceId,
        IReadOnlyCollection<Guid>? accessibleProfileIds,
        CancellationToken ct = default
    ) =>
        GetScopedByTimeOfDayAsync(
            tenantId,
            dateFromUtc,
            dateToUtc,
            currencyCode,
            resourceId,
            ToLegacyScopeFilter(accessibleProfileIds),
            ct
        );

    public async Task<IReadOnlyList<VenueMoneyTimeOfDayBucket>> GetScopedByTimeOfDayAsync(
        Guid tenantId,
        DateTime? dateFromUtc,
        DateTime? dateToUtc,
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

        var buckets = new List<VenueMoneyTimeOfDayBucket>(windows.Length);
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

            buckets.Add(
                new VenueMoneyTimeOfDayBucket(
                    w.Label,
                    w.Start,
                    w.End,
                    matching.Sum(x => Math.Max(x.EffectiveTotal, 0m)),
                    matching.Count,
                    curr
                )
            );
        }

        return buckets;
    }

    public Task<IReadOnlyList<VenueMoneyPaymentMethodItem>> GetPaymentMethodsAsync(
        Guid tenantId,
        DateTime? dateFromUtc,
        DateTime? dateToUtc,
        string? currencyCode,
        Guid? resourceId,
        IReadOnlyCollection<Guid>? accessibleProfileIds,
        CancellationToken ct = default
    ) =>
        GetScopedPaymentMethodsAsync(
            tenantId,
            dateFromUtc,
            dateToUtc,
            currencyCode,
            resourceId,
            ToLegacyScopeFilter(accessibleProfileIds),
            ct
        );

    public async Task<IReadOnlyList<VenueMoneyPaymentMethodItem>> GetScopedPaymentMethodsAsync(
        Guid tenantId,
        DateTime? dateFromUtc,
        DateTime? dateToUtc,
        string? currencyCode,
        Guid? resourceId,
        FinanceScopeQueryFilter scope,
        CancellationToken ct = default
    )
    {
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
                e.Method,
                Amount = e.AllocatedAmount > 0 ? e.AllocatedAmount : e.Amount,
                e.CurrencyCode,
            })
            .ToListAsync(ct);

        var curr = currencyCode ?? payData.FirstOrDefault()?.CurrencyCode ?? "EGP";
        var totalAmount = payData.Sum(x => x.Amount);
        var items = new List<VenueMoneyPaymentMethodItem>();

        foreach (var grp in payData.GroupBy(x => x.Method))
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

        if (items.Count == 0)
        {
            items.Add(new VenueMoneyPaymentMethodItem("Cash", 0m, 0, 0m, curr));
            items.Add(new VenueMoneyPaymentMethodItem("Card", 0m, 0, 0m, curr));
        }

        return items.OrderByDescending(x => x.Amount).ToList();
    }
}
