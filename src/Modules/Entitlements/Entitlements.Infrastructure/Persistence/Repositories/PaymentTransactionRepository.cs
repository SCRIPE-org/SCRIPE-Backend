using Core.Application.Common;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core implementation of IPaymentTransactionRepository.
/// </summary>
public class PaymentTransactionRepository : IPaymentTransactionRepository
{
    private readonly EntitlementsDbContext _db;
    private readonly IRlsElevationScope? _rlsElevation;

    public PaymentTransactionRepository(
        EntitlementsDbContext db,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _db = db;
        _rlsElevation = rlsElevation;
    }

    private IQueryable<PaymentTransaction> TransactionsQuery() =>
        _rlsElevation?.CurrentReason
            is RlsElevationReason.PlatformCrossTenant
                or RlsElevationReason.WebhookIngress
                or RlsElevationReason.BackgroundJob
            ? _db.PaymentTransactions.IgnoreQueryFilters()
            : _db.PaymentTransactions;

    public async Task<PaymentTransaction?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await TransactionsQuery()
            .FirstOrDefaultAsync(t => t.Id == id && !t.IsDeleted, ct);
    }

    public async Task<IReadOnlyList<PaymentTransaction>> GetByInvoiceAsync(
        Guid invoiceId,
        CancellationToken ct = default
    )
    {
        return await TransactionsQuery()
            .AsNoTracking()
            .Where(t => t.InvoiceId == invoiceId && !t.IsDeleted)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<PaymentTransaction>> GetByTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await TransactionsQuery()
            .AsNoTracking()
            .Where(t => t.TenantId == tenantId && !t.IsDeleted)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task<PaymentTransaction?> GetByGatewayTransactionIdAsync(
        string gatewayTransactionId,
        CancellationToken ct = default
    )
    {
        return await _db
            .PaymentTransactions.IgnoreQueryFilters()
            .FirstOrDefaultAsync(
                t => t.GatewayTransactionId == gatewayTransactionId && !t.IsDeleted,
                ct
            );
    }

    public async Task AddAsync(PaymentTransaction transaction, CancellationToken ct = default)
    {
        await _db.PaymentTransactions.AddAsync(transaction, ct);
    }

    public async Task<(
        IReadOnlyList<PaymentTransaction> Items,
        int TotalCount
    )> GetPagedByTenantAsync(Guid? tenantId, int page, int pageSize, CancellationToken ct = default)
    {
        PaginationBounds.Normalize(ref page, ref pageSize);
        var query = TransactionsQuery().AsNoTracking().Where(t => !t.IsDeleted);

        if (tenantId.HasValue)
            query = query.Where(t => t.TenantId == tenantId.Value);

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(t => t.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }
}
