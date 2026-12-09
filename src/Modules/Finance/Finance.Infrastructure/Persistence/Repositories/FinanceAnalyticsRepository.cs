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
}
