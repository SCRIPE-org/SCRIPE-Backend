using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Commission Invoice Repository component within the identity, billing, or system layers.
/// </summary>
public sealed class CommissionInvoiceRepository : ICommissionInvoiceRepository
{
    private readonly EntitlementsDbContext _db;
    private readonly IRlsElevationScope? _rlsElevation;

    public CommissionInvoiceRepository(
        EntitlementsDbContext db,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _db = db;
        _rlsElevation = rlsElevation;
    }

    private bool IsElevatedForCrossTenant =>
        _rlsElevation?.CurrentReason
            is RlsElevationReason.PlatformCrossTenant
                or RlsElevationReason.WebhookIngress
                or RlsElevationReason.BackgroundJob;

    private IQueryable<CommissionInvoice> InvoicesQuery() =>
        IsElevatedForCrossTenant
            ? _db.CommissionInvoices.IgnoreQueryFilters()
            : _db.CommissionInvoices;

    private IQueryable<CommissionLedgerEntry> LedgerEntriesQuery() =>
        IsElevatedForCrossTenant
            ? _db.CommissionLedgerEntries.IgnoreQueryFilters()
            : _db.CommissionLedgerEntries;

    public Task<CommissionInvoice?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        InvoicesQuery()
            .Include(i => i.LedgerEntries)
            .FirstOrDefaultAsync(i => i.Id == id && !i.IsDeleted, ct);

    /// <inheritdoc />
    public Task<CommissionInvoice?> GetForSystemChargeAsync(
        Guid id,
        CancellationToken ct = default
    ) =>
        _db
            .CommissionInvoices.IgnoreQueryFilters()
            .FirstOrDefaultAsync(i => i.Id == id && !i.IsDeleted, ct);

    public async Task<(IReadOnlyList<CommissionInvoice> Items, int TotalCount)> GetByTenantAsync(
        Guid tenantId,
        CommissionInvoiceStatus? status,
        int page,
        int pageSize,
        CancellationToken ct = default
    )
    {
        var query = InvoicesQuery()
            .AsNoTracking()
            .Where(i => i.TenantId == tenantId && !i.IsDeleted);
        if (status.HasValue)
            query = query.Where(i => i.Status == status.Value);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(i => i.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
        return (items, total);
    }

    public async Task<(IReadOnlyList<CommissionInvoice> Items, int TotalCount)> GetPagedAsync(
        Guid? tenantId,
        CommissionInvoiceStatus? status,
        DateTime? from,
        DateTime? toDate,
        int page,
        int pageSize,
        CancellationToken ct = default
    )
    {
        var query = InvoicesQuery().AsNoTracking().Where(i => !i.IsDeleted);
        if (tenantId.HasValue)
            query = query.Where(i => i.TenantId == tenantId.Value);
        if (status.HasValue)
            query = query.Where(i => i.Status == status.Value);
        if (from.HasValue)
            query = query.Where(i => i.CreatedAt >= from.Value);
        if (toDate.HasValue)
            query = query.Where(i => i.CreatedAt <= toDate.Value);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(i => i.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
        return (items, total);
    }

    public async Task<IReadOnlyList<CommissionInvoice>> GetPendingForRetryAsync(
        int maxAttempts,
        CancellationToken ct = default
    ) =>
        await _db
            .CommissionInvoices.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(i =>
                i.Status == CommissionInvoiceStatus.Pending
                && !i.IsDeleted
                && i.AutoChargeAttempts < maxAttempts
                && (i.NextRetryAt == null || i.NextRetryAt <= DateTime.UtcNow)
            )
            .OrderBy(i => i.DueDate)
            .ToListAsync(ct);

    public async Task<CommissionDashboardSummary> GetDashboardSummaryAsync(
        CancellationToken ct = default
    )
    {
        var now = DateTime.UtcNow;
        var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);

        // Unbilled total (from ledger entries)
        var unbilled = await LedgerEntriesQuery()
            .Where(e => e.Status == CommissionLedgerStatus.Unbilled && !e.IsDeleted)
            .SumAsync(e => (decimal?)e.CommissionAmount, ct)
            ?? 0m;

        var pending = await InvoicesQuery()
            .Where(i => i.Status == CommissionInvoiceStatus.Pending && !i.IsDeleted)
            .ToListAsync(ct);

        var overdue = await InvoicesQuery()
            .Where(i => i.Status == CommissionInvoiceStatus.Overdue && !i.IsDeleted)
            .ToListAsync(ct);

        var collectedThisMonth = await InvoicesQuery()
            .Where(i =>
                i.Status == CommissionInvoiceStatus.Paid && i.PaidAt >= monthStart && !i.IsDeleted
            )
            .SumAsync(i => (decimal?)i.TotalCommission, ct)
            ?? 0m;

        return new CommissionDashboardSummary(
            TotalUnbilledUsd: unbilled,
            PendingInvoiceCount: pending.Count,
            TotalPendingUsd: pending.Sum(i => i.TotalCommission),
            OverdueInvoiceCount: overdue.Count,
            TotalOverdueUsd: overdue.Sum(i => i.TotalCommission),
            CollectedThisMonthUsd: collectedThisMonth
        );
    }

    public async Task AddAsync(CommissionInvoice invoice, CancellationToken ct = default) =>
        await _db.CommissionInvoices.AddAsync(invoice, ct);

    public void Update(CommissionInvoice invoice) => _db.CommissionInvoices.Update(invoice);

    public async Task<int> GetNextSequenceNumberAsync(CancellationToken ct = default)
    {
        var max = await _db
            .CommissionInvoices.IgnoreQueryFilters()
            .Select(i => (int?)i.SequenceNumber)
            .MaxAsync(ct);
        return (max ?? 0) + 1;
    }
}
