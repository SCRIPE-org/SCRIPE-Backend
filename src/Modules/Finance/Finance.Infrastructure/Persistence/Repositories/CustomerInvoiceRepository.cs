using Core.Infrastructure.Persistence;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finance.Infrastructure.Persistence.Repositories;

/// <summary>
/// Represents the CustomerInvoiceRepository type.
/// </summary>
public sealed class CustomerInvoiceRepository
    : Repository<CustomerInvoice, Guid>,
        ICustomerInvoiceRepository
{
    public CustomerInvoiceRepository(FinanceDbContext context)
        : base(context) { }

    public Task<bool> InvoiceNumberExistsAsync(
        string invoiceNumber,
        CancellationToken ct = default
    ) => AsNoTracking().AnyAsync(e => e.InvoiceNumber == invoiceNumber, ct);

    public Task<CustomerInvoice?> GetByReservationIdAsync(
        Guid reservationId,
        CancellationToken ct = default
    ) => AsQueryable().FirstOrDefaultAsync(e => e.ReservationId == reservationId, ct);

    public Task<CustomerInvoice?> GetByReservationIdForTenantAsync(
        Guid tenantId,
        Guid reservationId,
        CancellationToken ct = default
    ) =>
        AsQueryableIgnoreFilters()
            .FirstOrDefaultAsync(
                e => e.TenantId == tenantId && e.ReservationId == reservationId,
                ct
            );

    public Task<CustomerInvoice?> GetBySourceReferenceAsync(
        Guid tenantId,
        string sourceReference,
        CancellationToken ct = default
    ) =>
        AsQueryableIgnoreFilters()
            .FirstOrDefaultAsync(
                e => e.TenantId == tenantId && e.SourceReference == sourceReference,
                ct
            );

    public Task<CustomerInvoice?> GetByInvoiceNumberAsync(
        Guid tenantId,
        string invoiceNumber,
        CancellationToken ct = default
    ) =>
        AsQueryableIgnoreFilters()
            .FirstOrDefaultAsync(
                e => e.TenantId == tenantId && e.InvoiceNumber == invoiceNumber,
                ct
            );

    public async Task<IReadOnlyList<CustomerInvoice>> GetBySourceReferencesAsync(
        Guid tenantId,
        IReadOnlyCollection<string> sourceReferences,
        CancellationToken ct = default
    )
    {
        if (sourceReferences.Count == 0)
            return Array.Empty<CustomerInvoice>();

        return await AsQueryableIgnoreFilters()
            .Where(e => e.TenantId == tenantId && sourceReferences.Contains(e.SourceReference))
            .ToListAsync(ct);
    }

    public async Task<(IReadOnlyList<CustomerInvoice> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? reservationId = null,
        Guid? payerPartyId = null,
        IReadOnlyCollection<Guid>? accessibleFacilityResourceProfileIds = null,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking();

        if (reservationId.HasValue)
            query = query.Where(e => e.ReservationId == reservationId.Value);

        if (payerPartyId.HasValue)
            query = query.Where(e => e.PayerPartyId == payerPartyId.Value);

        if (accessibleFacilityResourceProfileIds is not null)
        {
            query = query.Where(e =>
                !e.FacilityResourceProfileId.HasValue
                || accessibleFacilityResourceProfileIds.Contains(e.FacilityResourceProfileId.Value)
            );
        }

        var total = await query.CountAsync(ct);
        var normalizedPage = Math.Max(page, 1);
        var normalizedPageSize = Math.Clamp(pageSize, 1, 100);
        var offset = ((long)normalizedPage - 1) * normalizedPageSize;
        if (offset >= total)
            return (Array.Empty<CustomerInvoice>(), total);

        var items = await query
            .OrderByDescending(e => e.IssuedAtUtc)
            .ThenByDescending(e => e.CreatedAt)
            .Skip((int)offset)
            .Take(normalizedPageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task<IReadOnlyList<Guid>> GetDistinctFacilityResourceProfileIdsAsync(
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(e => e.FacilityResourceProfileId.HasValue)
            .Select(e => e.FacilityResourceProfileId!.Value)
            .Distinct()
            .ToListAsync(ct);
}
