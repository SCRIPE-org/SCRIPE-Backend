using Core.Domain.Enums;
using Finance.Application.Abstractions;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finance.Infrastructure.Persistence.Repositories;

/// <summary>
/// Multi-provider analytical repository enforcing operational scope on receivables, payments, and
/// refunds (including line-level attribution on consolidated invoices).
/// </summary>
public sealed partial class FinanceAnalyticsRepository : IFinanceAnalyticsRepository
{
    private readonly FinanceDbContext _context;

    public FinanceAnalyticsRepository(FinanceDbContext context)
    {
        _context = context;
    }

    internal sealed record ScopedInvoiceFact(
        string CurrencyCode,
        DateTime IssuedAtUtc,
        Guid? ResourceId,
        decimal EffectiveTotal,
        decimal Outstanding
    );

    internal sealed record ScopedRefundFact(
        DateTime RefundedAtUtc,
        decimal Amount,
        string CurrencyCode
    );

    private static FinanceScopeQueryFilter ToLegacyScopeFilter(
        IReadOnlyCollection<Guid>? accessibleProfileIds
    ) =>
        accessibleProfileIds is null
            ? new FinanceScopeQueryFilter(true, [], [], [], [], [])
            : new FinanceScopeQueryFilter(false, [], [], [], accessibleProfileIds, []);

    private async Task<List<ScopedInvoiceFact>> FetchScopedInvoicesAsync(
        Guid tenantId,
        DateTime? dateFromUtc,
        DateTime? dateToUtc,
        string? currencyCode,
        Guid? resourceId,
        FinanceScopeQueryFilter scope,
        bool requireResourceId,
        CancellationToken ct
    )
    {
        var baseQuery = _context
            .CustomerInvoices.AsNoTracking()
            .Where(e => e.TenantId == tenantId && !e.IsDeleted);

        if (requireResourceId)
            baseQuery = baseQuery.Where(e => e.SchedulableResourceId.HasValue);
        else if (resourceId.HasValue)
            baseQuery = baseQuery.Where(e => e.SchedulableResourceId == resourceId.Value);

        if (dateFromUtc.HasValue)
            baseQuery = baseQuery.Where(e => e.IssuedAtUtc >= dateFromUtc.Value);
        if (dateToUtc.HasValue)
            baseQuery = baseQuery.Where(e => e.IssuedAtUtc <= dateToUtc.Value);
        if (!string.IsNullOrWhiteSpace(currencyCode))
            baseQuery = baseQuery.Where(e => e.CurrencyCode == currencyCode);

        var hasExplicitFilters =
            scope.FilterBranchId.HasValue
            || scope.FilterSiteId.HasValue
            || scope.FilterDepartmentId.HasValue
            || scope.FilterProfileId.HasValue;

        if (scope.IsTenantWide && !hasExplicitFilters)
        {
            var tenantScoped = baseQuery.ApplyInvoiceScope(_context, scope);
            return await tenantScoped
                .Select(e => new ScopedInvoiceFact(
                    e.CurrencyCode,
                    e.IssuedAtUtc,
                    e.SchedulableResourceId,
                    e.TotalAmount + e.AdjustmentAmount,
                    (e.TotalAmount + e.AdjustmentAmount) - e.PaidAmount
                ))
                .ToListAsync(ct);
        }

        // Non-consolidated invoices resolved from invoice header scope (strictly excludes null-scope).
        var nonConsolidated = baseQuery
            .Where(e => e.ScopeLevel != OperationalScopeLevel.Consolidated)
            .ApplyInvoiceScope(_context, scope);

        var headerFacts = await nonConsolidated
            .Select(e => new ScopedInvoiceFact(
                e.CurrencyCode,
                e.IssuedAtUtc,
                e.SchedulableResourceId,
                e.TotalAmount + e.AdjustmentAmount,
                (e.TotalAmount + e.AdjustmentAmount) - e.PaidAmount
            ))
            .ToListAsync(ct);

        // Consolidated invoices resolve revenue & outstanding strictly at the authorized line level.
        var lineBase = _context
            .CustomerInvoiceLines.AsNoTracking()
            .Where(l => l.TenantId == tenantId && !l.IsDeleted)
            .ApplyLineScope(scope);

        var consolidatedFacts = await (
            from l in lineBase
            join i in baseQuery.Where(inv => inv.ScopeLevel == OperationalScopeLevel.Consolidated)
                on l.InvoiceId equals i.Id
            select new ScopedInvoiceFact(
                i.CurrencyCode,
                i.IssuedAtUtc,
                i.SchedulableResourceId,
                l.TotalAmount,
                l.TotalAmount
                    - (
                        l.AllocatedAmount - l.RefundedAmount > 0m
                            ? l.AllocatedAmount - l.RefundedAmount
                            : 0m
                    )
            )
        ).ToListAsync(ct);

        headerFacts.AddRange(consolidatedFacts);
        return headerFacts;
    }

    private IQueryable<RecordedPayment> BuildScopedPaymentsQuery(
        Guid tenantId,
        DateTime? dateFromUtc,
        DateTime? dateToUtc,
        string? currencyCode,
        Guid? resourceId,
        FinanceScopeQueryFilter scope,
        bool requireResourceId = false
    )
    {
        var query = _context
            .RecordedPayments.AsNoTracking()
            .Where(e => e.TenantId == tenantId && !e.IsDeleted);

        if (requireResourceId)
            query = query.Where(e => e.SchedulableResourceId.HasValue);
        else if (resourceId.HasValue)
            query = query.Where(e => e.SchedulableResourceId == resourceId.Value);

        if (dateFromUtc.HasValue)
            query = query.Where(e => e.RecordedAtUtc >= dateFromUtc.Value);
        if (dateToUtc.HasValue)
            query = query.Where(e => e.RecordedAtUtc <= dateToUtc.Value);
        if (!string.IsNullOrWhiteSpace(currencyCode))
            query = query.Where(e => e.CurrencyCode == currencyCode);

        return query.ApplyPaymentScope(scope);
    }

    private async Task<List<ScopedRefundFact>> FetchScopedRefundsAsync(
        Guid tenantId,
        DateTime? dateFromUtc,
        DateTime? dateToUtc,
        string? currencyCode,
        Guid? resourceId,
        FinanceScopeQueryFilter scope,
        CancellationToken ct
    )
    {
        var refBase = _context
            .PaymentRefunds.AsNoTracking()
            .Where(r => r.TenantId == tenantId && !r.IsDeleted);

        if (dateFromUtc.HasValue)
            refBase = refBase.Where(r => r.RefundedAtUtc >= dateFromUtc.Value);
        if (dateToUtc.HasValue)
            refBase = refBase.Where(r => r.RefundedAtUtc <= dateToUtc.Value);
        if (!string.IsNullOrWhiteSpace(currencyCode))
            refBase = refBase.Where(r => r.CurrencyCode == currencyCode);

        var hasExplicitFilters =
            scope.FilterBranchId.HasValue
            || scope.FilterSiteId.HasValue
            || scope.FilterDepartmentId.HasValue
            || scope.FilterProfileId.HasValue
            || resourceId.HasValue;

        if (scope.IsTenantWide && !hasExplicitFilters)
        {
            return await refBase
                .Select(r => new ScopedRefundFact(r.RefundedAtUtc, r.Amount, r.CurrencyCode))
                .ToListAsync(ct);
        }

        // 1. Line-attributed refunds: count strictly the refund lines whose invoice line is in scope.
        var lineRefundsQuery =
            from rl in _context
                .PaymentRefundLines.AsNoTracking()
                .Where(x => x.TenantId == tenantId && !x.IsDeleted)
            join r in refBase on rl.PaymentRefundId equals r.Id
            join il in _context
                .CustomerInvoiceLines.AsNoTracking()
                .Where(x => x.TenantId == tenantId && !x.IsDeleted)
                .ApplyLineScope(scope)
                on rl.CustomerInvoiceLineId equals il.Id
            join inv in _context
                .CustomerInvoices.AsNoTracking()
                .Where(i =>
                    i.TenantId == tenantId
                    && !i.IsDeleted
                    && (!resourceId.HasValue || i.SchedulableResourceId == resourceId.Value)
                )
                on il.InvoiceId equals inv.Id
            select new ScopedRefundFact(r.RefundedAtUtc, rl.Amount, r.CurrencyCode);

        var lineRefundFacts = await lineRefundsQuery.ToListAsync(ct);

        // 2. Unsplit single-branch refunds (no PaymentRefundLines): both parent invoice and payment
        // must pass caller operational scope + optional resource filter.
        var scopedInvHeaders = _context
            .CustomerInvoices.AsNoTracking()
            .Where(i =>
                i.TenantId == tenantId
                && !i.IsDeleted
                && i.ScopeLevel != OperationalScopeLevel.Consolidated
                && (!resourceId.HasValue || i.SchedulableResourceId == resourceId.Value)
            )
            .ApplyInvoiceScope(_context, scope);

        var scopedPayments = BuildScopedPaymentsQuery(
            tenantId,
            dateFromUtc: null,
            dateToUtc: null,
            currencyCode: null,
            resourceId,
            scope
        );

        var unsplitRefundFacts = await refBase
            .Where(r =>
                !_context.PaymentRefundLines.Any(rl => !rl.IsDeleted && rl.PaymentRefundId == r.Id)
                && scopedInvHeaders.Any(i => i.Id == r.CustomerInvoiceId)
                && scopedPayments.Any(p => p.Id == r.RecordedPaymentId)
            )
            .Select(r => new ScopedRefundFact(r.RefundedAtUtc, r.Amount, r.CurrencyCode))
            .ToListAsync(ct);

        lineRefundFacts.AddRange(unsplitRefundFacts);
        return lineRefundFacts;
    }

    internal sealed record CurrencyOutstandingAggregate(decimal Outstanding, int Count);

    internal sealed record CurrencyPaymentAggregate(
        decimal Collected,
        int PaymentCount,
        int UnallocatedCount,
        decimal UnallocatedSum
    );

    private IQueryable<CustomerInvoice> BuildScopedInvoiceBaseQuery(
        Guid tenantId,
        DateTime? dateFromUtc,
        DateTime? dateToUtc,
        string? currencyCode,
        Guid? resourceId,
        bool requireResourceId
    )
    {
        var baseQuery = _context
            .CustomerInvoices.AsNoTracking()
            .Where(e => e.TenantId == tenantId && !e.IsDeleted);

        if (requireResourceId)
            baseQuery = baseQuery.Where(e => e.SchedulableResourceId.HasValue);
        else if (resourceId.HasValue)
            baseQuery = baseQuery.Where(e => e.SchedulableResourceId == resourceId.Value);

        if (dateFromUtc.HasValue)
            baseQuery = baseQuery.Where(e => e.IssuedAtUtc >= dateFromUtc.Value);
        if (dateToUtc.HasValue)
            baseQuery = baseQuery.Where(e => e.IssuedAtUtc <= dateToUtc.Value);
        if (!string.IsNullOrWhiteSpace(currencyCode))
            baseQuery = baseQuery.Where(e => e.CurrencyCode == currencyCode);

        return baseQuery;
    }

    private static bool HasExplicitInvoiceScopeFilters(FinanceScopeQueryFilter scope) =>
        scope.FilterBranchId.HasValue
        || scope.FilterSiteId.HasValue
        || scope.FilterDepartmentId.HasValue
        || scope.FilterProfileId.HasValue;

    private async Task<Dictionary<string, decimal>> FetchScopedCommercialValueByCurrencyAsync(
        Guid tenantId,
        DateTime? dateFromUtc,
        DateTime? dateToUtc,
        string? currencyCode,
        Guid? resourceId,
        FinanceScopeQueryFilter scope,
        CancellationToken ct
    )
    {
        var baseQuery = BuildScopedInvoiceBaseQuery(
            tenantId,
            dateFromUtc,
            dateToUtc,
            currencyCode,
            resourceId,
            requireResourceId: false
        );

        var totals = new Dictionary<string, decimal>(StringComparer.Ordinal);
        if (scope.IsTenantWide && !HasExplicitInvoiceScopeFilters(scope))
        {
            var rows = await baseQuery
                .ApplyInvoiceScope(_context, scope)
                .GroupBy(e => e.CurrencyCode)
                .Select(g => new
                {
                    CurrencyCode = g.Key,
                    CommercialValue = g.Sum(e =>
                        e.TotalAmount + e.AdjustmentAmount > 0m
                            ? e.TotalAmount + e.AdjustmentAmount
                            : 0m
                    ),
                })
                .ToListAsync(ct);

            foreach (var row in rows)
                totals[row.CurrencyCode] = row.CommercialValue;

            return totals;
        }

        var headerRows = await baseQuery
            .Where(e => e.ScopeLevel != OperationalScopeLevel.Consolidated)
            .ApplyInvoiceScope(_context, scope)
            .GroupBy(e => e.CurrencyCode)
            .Select(g => new
            {
                CurrencyCode = g.Key,
                CommercialValue = g.Sum(e =>
                    e.TotalAmount + e.AdjustmentAmount > 0m
                        ? e.TotalAmount + e.AdjustmentAmount
                        : 0m
                ),
            })
            .ToListAsync(ct);

        foreach (var row in headerRows)
            totals[row.CurrencyCode] =
                totals.GetValueOrDefault(row.CurrencyCode) + row.CommercialValue;

        var lineBase = _context
            .CustomerInvoiceLines.AsNoTracking()
            .Where(l => l.TenantId == tenantId && !l.IsDeleted)
            .ApplyLineScope(scope);

        var consolidatedRows = await (
            from l in lineBase
            join i in baseQuery.Where(inv => inv.ScopeLevel == OperationalScopeLevel.Consolidated)
                on l.InvoiceId equals i.Id
            group l by i.CurrencyCode into g
            select new
            {
                CurrencyCode = g.Key,
                CommercialValue = g.Sum(l => l.TotalAmount > 0m ? l.TotalAmount : 0m),
            }
        ).ToListAsync(ct);

        foreach (var row in consolidatedRows)
            totals[row.CurrencyCode] =
                totals.GetValueOrDefault(row.CurrencyCode) + row.CommercialValue;

        return totals;
    }

    private async Task<
        Dictionary<string, CurrencyOutstandingAggregate>
    > FetchScopedOutstandingByCurrencyAsync(
        Guid tenantId,
        string? currencyCode,
        Guid? resourceId,
        FinanceScopeQueryFilter scope,
        CancellationToken ct
    )
    {
        var baseQuery = BuildScopedInvoiceBaseQuery(
            tenantId,
            dateFromUtc: null,
            dateToUtc: null,
            currencyCode,
            resourceId,
            requireResourceId: false
        );

        var totals = new Dictionary<string, CurrencyOutstandingAggregate>(StringComparer.Ordinal);
        if (scope.IsTenantWide && !HasExplicitInvoiceScopeFilters(scope))
        {
            var rows = await baseQuery
                .ApplyInvoiceScope(_context, scope)
                .Where(e => (e.TotalAmount + e.AdjustmentAmount) - e.PaidAmount > 0m)
                .GroupBy(e => e.CurrencyCode)
                .Select(g => new
                {
                    CurrencyCode = g.Key,
                    Outstanding = g.Sum(e => (e.TotalAmount + e.AdjustmentAmount) - e.PaidAmount),
                    Count = g.Count(),
                })
                .ToListAsync(ct);

            foreach (var row in rows)
                totals[row.CurrencyCode] = new CurrencyOutstandingAggregate(
                    row.Outstanding,
                    row.Count
                );

            return totals;
        }

        var headerRows = await baseQuery
            .Where(e =>
                e.ScopeLevel != OperationalScopeLevel.Consolidated
                && (e.TotalAmount + e.AdjustmentAmount) - e.PaidAmount > 0m
            )
            .ApplyInvoiceScope(_context, scope)
            .GroupBy(e => e.CurrencyCode)
            .Select(g => new
            {
                CurrencyCode = g.Key,
                Outstanding = g.Sum(e => (e.TotalAmount + e.AdjustmentAmount) - e.PaidAmount),
                Count = g.Count(),
            })
            .ToListAsync(ct);

        foreach (var row in headerRows)
        {
            var existing = totals.GetValueOrDefault(row.CurrencyCode);
            totals[row.CurrencyCode] = new CurrencyOutstandingAggregate(
                (existing?.Outstanding ?? 0m) + row.Outstanding,
                (existing?.Count ?? 0) + row.Count
            );
        }

        var lineBase = _context
            .CustomerInvoiceLines.AsNoTracking()
            .Where(l => l.TenantId == tenantId && !l.IsDeleted)
            .ApplyLineScope(scope);

        var consolidatedRows = await (
            from l in lineBase
            join i in baseQuery.Where(inv => inv.ScopeLevel == OperationalScopeLevel.Consolidated)
                on l.InvoiceId equals i.Id
            let netAllocated = l.AllocatedAmount - l.RefundedAmount > 0m
                ? l.AllocatedAmount - l.RefundedAmount
                : 0m
            let outstanding = l.TotalAmount - netAllocated
            where outstanding > 0m
            group outstanding by i.CurrencyCode into g
            select new
            {
                CurrencyCode = g.Key,
                Outstanding = g.Sum(),
                Count = g.Count(),
            }
        ).ToListAsync(ct);

        foreach (var row in consolidatedRows)
        {
            var existing = totals.GetValueOrDefault(row.CurrencyCode);
            totals[row.CurrencyCode] = new CurrencyOutstandingAggregate(
                (existing?.Outstanding ?? 0m) + row.Outstanding,
                (existing?.Count ?? 0) + row.Count
            );
        }

        return totals;
    }

    private async Task<Dictionary<string, decimal>> FetchScopedRefundSummaryByCurrencyAsync(
        Guid tenantId,
        DateTime? dateFromUtc,
        DateTime? dateToUtc,
        string? currencyCode,
        Guid? resourceId,
        FinanceScopeQueryFilter scope,
        CancellationToken ct
    )
    {
        var refBase = _context
            .PaymentRefunds.AsNoTracking()
            .Where(r => r.TenantId == tenantId && !r.IsDeleted);

        if (dateFromUtc.HasValue)
            refBase = refBase.Where(r => r.RefundedAtUtc >= dateFromUtc.Value);
        if (dateToUtc.HasValue)
            refBase = refBase.Where(r => r.RefundedAtUtc <= dateToUtc.Value);
        if (!string.IsNullOrWhiteSpace(currencyCode))
            refBase = refBase.Where(r => r.CurrencyCode == currencyCode);

        var totals = new Dictionary<string, decimal>(StringComparer.Ordinal);
        var hasExplicitFilters = HasExplicitInvoiceScopeFilters(scope) || resourceId.HasValue;

        if (scope.IsTenantWide && !hasExplicitFilters)
        {
            var rows = await refBase
                .GroupBy(r => r.CurrencyCode)
                .Select(g => new { CurrencyCode = g.Key, TotalRefunds = g.Sum(r => r.Amount) })
                .ToListAsync(ct);

            foreach (var row in rows)
                totals[row.CurrencyCode] = row.TotalRefunds;

            return totals;
        }

        var lineRows = await (
            from rl in _context
                .PaymentRefundLines.AsNoTracking()
                .Where(x => x.TenantId == tenantId && !x.IsDeleted)
            join r in refBase on rl.PaymentRefundId equals r.Id
            join il in _context
                .CustomerInvoiceLines.AsNoTracking()
                .Where(x => x.TenantId == tenantId && !x.IsDeleted)
                .ApplyLineScope(scope)
                on rl.CustomerInvoiceLineId equals il.Id
            join inv in _context
                .CustomerInvoices.AsNoTracking()
                .Where(i =>
                    i.TenantId == tenantId
                    && !i.IsDeleted
                    && (!resourceId.HasValue || i.SchedulableResourceId == resourceId.Value)
                )
                on il.InvoiceId equals inv.Id
            group rl by r.CurrencyCode into g
            select new { CurrencyCode = g.Key, TotalRefunds = g.Sum(x => x.Amount) }
        ).ToListAsync(ct);

        foreach (var row in lineRows)
            totals[row.CurrencyCode] =
                totals.GetValueOrDefault(row.CurrencyCode) + row.TotalRefunds;

        var scopedInvHeaders = _context
            .CustomerInvoices.AsNoTracking()
            .Where(i =>
                i.TenantId == tenantId
                && !i.IsDeleted
                && i.ScopeLevel != OperationalScopeLevel.Consolidated
                && (!resourceId.HasValue || i.SchedulableResourceId == resourceId.Value)
            )
            .ApplyInvoiceScope(_context, scope);

        var scopedPayments = BuildScopedPaymentsQuery(
            tenantId,
            dateFromUtc: null,
            dateToUtc: null,
            currencyCode: null,
            resourceId,
            scope
        );

        var unsplitRows = await refBase
            .Where(r =>
                !_context.PaymentRefundLines.Any(rl => !rl.IsDeleted && rl.PaymentRefundId == r.Id)
                && scopedInvHeaders.Any(i => i.Id == r.CustomerInvoiceId)
                && scopedPayments.Any(p => p.Id == r.RecordedPaymentId)
            )
            .GroupBy(r => r.CurrencyCode)
            .Select(g => new { CurrencyCode = g.Key, TotalRefunds = g.Sum(r => r.Amount) })
            .ToListAsync(ct);

        foreach (var row in unsplitRows)
            totals[row.CurrencyCode] =
                totals.GetValueOrDefault(row.CurrencyCode) + row.TotalRefunds;

        return totals;
    }
}
