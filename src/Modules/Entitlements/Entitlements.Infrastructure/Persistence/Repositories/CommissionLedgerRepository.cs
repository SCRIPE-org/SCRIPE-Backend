using Core.Application.RowLevelSecurity;
using Core.Domain.Enums;
using Core.Domain.RowLevelSecurity;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Commission Ledger Repository component within the identity, billing, or system layers.
/// </summary>
public sealed class CommissionLedgerRepository : ICommissionLedgerRepository
{
    private readonly EntitlementsDbContext _db;
    private readonly IRlsElevationScope? _rlsElevation;

    public CommissionLedgerRepository(
        EntitlementsDbContext db,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _db = db;
        _rlsElevation = rlsElevation;
    }

    public Task<CommissionLedgerEntry?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        _db.CommissionLedgerEntries.FirstOrDefaultAsync(e => e.Id == id && !e.IsDeleted, ct);

    public async Task<IReadOnlyList<CommissionLedgerEntry>> GetUnbilledByTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    ) =>
        await _db
            .CommissionLedgerEntries.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(e =>
                e.TenantId == tenantId
                && e.Status == CommissionLedgerStatus.Unbilled
                && !e.IsDeleted
            )
            .OrderBy(e => e.CreatedAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<CommissionLedgerEntry>> GetAllUnbilledAsync(
        CancellationToken ct = default
    ) =>
        await _db
            .CommissionLedgerEntries.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(e => e.Status == CommissionLedgerStatus.Unbilled && !e.IsDeleted)
            .OrderBy(e => e.TenantId)
            .ThenBy(e => e.CreatedAt)
            .ToListAsync(ct);

    public async Task<decimal> GetTotalUnbilledAmountAsync(
        Guid tenantId,
        Currency currency,
        CancellationToken ct = default
    )
    {
        var total = await _db
            .CommissionLedgerEntries.IgnoreQueryFilters()
            .Where(e =>
                e.TenantId == tenantId
                && e.Currency == currency
                && e.Status == CommissionLedgerStatus.Unbilled
                && !e.IsDeleted
            )
            .SumAsync(e => (decimal?)e.CommissionAmount, ct);
        return total ?? 0m;
    }

    public async Task<IReadOnlyList<CommissionLedgerEntry>> GetByInvoiceAsync(
        Guid invoiceId,
        CancellationToken ct = default
    ) =>
        await _db
            .CommissionLedgerEntries.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(e => e.CommissionInvoiceId == invoiceId && !e.IsDeleted)
            .ToListAsync(ct);

    public async Task<(IReadOnlyList<CommissionLedgerEntry> Items, int TotalCount)> GetPagedAsync(
        Guid? tenantId,
        CommissionLedgerStatus? status,
        PaymentGatewayType? gateway,
        DateTime? from,
        DateTime? toDate,
        int page,
        int pageSize,
        CancellationToken ct = default
    )
    {
        var query = _db.CommissionLedgerEntries.AsNoTracking().Where(e => !e.IsDeleted);

        if (tenantId.HasValue)
            query = query.Where(e => e.TenantId == tenantId.Value);
        if (status.HasValue)
            query = query.Where(e => e.Status == status.Value);
        if (gateway.HasValue)
            query = query.Where(e => e.Gateway == gateway.Value);
        if (from.HasValue)
            query = query.Where(e => e.CreatedAt >= from.Value);
        if (toDate.HasValue)
            query = query.Where(e => e.CreatedAt <= toDate.Value);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(e => e.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task AddAsync(CommissionLedgerEntry entry, CancellationToken ct = default) =>
        await _db.CommissionLedgerEntries.AddAsync(entry, ct);

    public async Task AddRangeAsync(
        IEnumerable<CommissionLedgerEntry> entries,
        CancellationToken ct = default
    ) => await _db.CommissionLedgerEntries.AddRangeAsync(entries, ct);

    public async Task<int> MarkAsInvoicedAsync(
        IEnumerable<Guid> entryIds,
        Guid invoiceId,
        CancellationToken ct = default
    )
    {
        var ids = entryIds.ToHashSet();
        using var _ = _rlsElevation?.Begin(
            RlsElevationReason.BackgroundJob,
            "CommissionLedgerRepository.MarkAsInvoicedAsync"
        );
        return await _db
            .CommissionLedgerEntries.IgnoreQueryFilters()
            .Where(e =>
                ids.Contains(e.Id) && e.Status == CommissionLedgerStatus.Unbilled && !e.IsDeleted
            )
            .ExecuteUpdateAsync(
                s =>
                    s.SetProperty(e => e.Status, CommissionLedgerStatus.Invoiced)
                        .SetProperty(e => e.CommissionInvoiceId, invoiceId),
                ct
            );
    }

    public async Task MarkAsPaidAsync(IEnumerable<Guid> entryIds, CancellationToken ct = default)
    {
        var ids = entryIds.ToHashSet();
        using var _ = _rlsElevation?.Begin(
            RlsElevationReason.BackgroundJob,
            "CommissionLedgerRepository.MarkAsPaidAsync"
        );
        var entries = await _db
            .CommissionLedgerEntries.IgnoreQueryFilters()
            .Where(e => ids.Contains(e.Id) && !e.IsDeleted)
            .ToListAsync(ct);
        foreach (var entry in entries)
            entry.Status = CommissionLedgerStatus.Paid;
    }

    public async Task MarkAsWaivedAsync(
        IEnumerable<Guid> entryIds,
        string? reason,
        CancellationToken ct = default
    )
    {
        var ids = entryIds.ToHashSet();
        var entries = await _db
            .CommissionLedgerEntries.IgnoreQueryFilters()
            .Where(e => ids.Contains(e.Id) && !e.IsDeleted)
            .ToListAsync(ct);
        foreach (var entry in entries)
        {
            entry.Status = CommissionLedgerStatus.Waived;
            entry.Notes = reason;
        }
    }
}
