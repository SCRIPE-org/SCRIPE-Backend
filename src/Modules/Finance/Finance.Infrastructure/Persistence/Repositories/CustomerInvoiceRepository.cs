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

    public Task<(IReadOnlyList<CustomerInvoice> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? reservationId = null,
        Guid? payerPartyId = null,
        IReadOnlyCollection<Guid>? accessibleFacilityResourceProfileIds = null,
        CancellationToken ct = default
    ) =>
        GetPagedAsync(
            page,
            pageSize,
            reservationId,
            payerPartyId,
            accessibleFacilityResourceProfileIds,
            sortBy: null,
            sortDirection: null,
            ct
        );

    public async Task<(IReadOnlyList<CustomerInvoice> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? reservationId,
        Guid? payerPartyId,
        IReadOnlyCollection<Guid>? accessibleFacilityResourceProfileIds,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    )
    {
        var query = BuildScopedQuery(
            reservationId,
            payerPartyId,
            accessibleFacilityResourceProfileIds
        );

        var total = await query.CountAsync(ct);
        var normalizedPage = Math.Max(page, 1);
        var normalizedPageSize = Math.Clamp(pageSize, 1, 100);
        var offset = ((long)normalizedPage - 1) * normalizedPageSize;
        if (offset >= total)
            return (Array.Empty<CustomerInvoice>(), total);

        var items = await ApplySort(query, sortBy, sortDirection)
            .Skip((int)offset)
            .Take(normalizedPageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task<IReadOnlyList<CustomerInvoice>> GetBoundedMatchingAsync(
        Guid? reservationId,
        Guid? payerPartyId,
        IReadOnlyCollection<Guid>? accessibleFacilityResourceProfileIds,
        int maxRows,
        CancellationToken ct = default
    )
    {
        var boundedMax = Math.Clamp(maxRows, 1, 1000);
        return await BuildScopedQuery(
                reservationId,
                payerPartyId,
                accessibleFacilityResourceProfileIds
            )
            .OrderByDescending(e => e.IssuedAtUtc)
            .ThenByDescending(e => e.CreatedAt)
            .ThenBy(e => e.Id)
            .Take(boundedMax)
            .ToListAsync(ct);
    }

    private IQueryable<CustomerInvoice> BuildScopedQuery(
        Guid? reservationId,
        Guid? payerPartyId,
        IReadOnlyCollection<Guid>? accessibleFacilityResourceProfileIds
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

        return query;
    }

    private static IOrderedQueryable<CustomerInvoice> ApplySort(
        IQueryable<CustomerInvoice> query,
        string? sortBy,
        string? sortDirection
    )
    {
        var descending = !string.Equals(
            sortDirection?.Trim(),
            "asc",
            StringComparison.OrdinalIgnoreCase
        );

        return (sortBy?.Trim().ToLowerInvariant()) switch
        {
            "invoicenumber" => descending
                ? query.OrderByDescending(e => e.InvoiceNumber).ThenBy(e => e.Id)
                : query.OrderBy(e => e.InvoiceNumber).ThenBy(e => e.Id),
            "status" => descending
                ? query.OrderByDescending(e => e.Status).ThenBy(e => e.Id)
                : query.OrderBy(e => e.Status).ThenBy(e => e.Id),
            "totalamount" => descending
                ? query.OrderByDescending(e => e.TotalAmount).ThenBy(e => e.Id)
                : query.OrderBy(e => e.TotalAmount).ThenBy(e => e.Id),
            "effectivetotalamount" => descending
                ? query
                    .OrderByDescending(e =>
                        (e.TotalAmount + e.AdjustmentAmount) > 0m
                            ? (e.TotalAmount + e.AdjustmentAmount)
                            : 0m
                    )
                    .ThenBy(e => e.Id)
                : query
                    .OrderBy(e =>
                        (e.TotalAmount + e.AdjustmentAmount) > 0m
                            ? (e.TotalAmount + e.AdjustmentAmount)
                            : 0m
                    )
                    .ThenBy(e => e.Id),
            "paidamount" => descending
                ? query.OrderByDescending(e => e.PaidAmount).ThenBy(e => e.Id)
                : query.OrderBy(e => e.PaidAmount).ThenBy(e => e.Id),
            "outstandingamount" => descending
                ? query
                    .OrderByDescending(e =>
                        (
                            (
                                (e.TotalAmount + e.AdjustmentAmount) > 0m
                                    ? (e.TotalAmount + e.AdjustmentAmount)
                                    : 0m
                            ) - e.PaidAmount
                        ) > 0m
                            ? (
                                (e.TotalAmount + e.AdjustmentAmount) > 0m
                                    ? (e.TotalAmount + e.AdjustmentAmount)
                                    : 0m
                            ) - e.PaidAmount
                            : 0m
                    )
                    .ThenBy(e => e.Id)
                : query
                    .OrderBy(e =>
                        (
                            (
                                (e.TotalAmount + e.AdjustmentAmount) > 0m
                                    ? (e.TotalAmount + e.AdjustmentAmount)
                                    : 0m
                            ) - e.PaidAmount
                        ) > 0m
                            ? (
                                (e.TotalAmount + e.AdjustmentAmount) > 0m
                                    ? (e.TotalAmount + e.AdjustmentAmount)
                                    : 0m
                            ) - e.PaidAmount
                            : 0m
                    )
                    .ThenBy(e => e.Id),
            "issuedat" or "issuedatutc" => descending
                ? query.OrderByDescending(e => e.IssuedAtUtc).ThenBy(e => e.Id)
                : query.OrderBy(e => e.IssuedAtUtc).ThenBy(e => e.Id),
            "dueat" or "dueatutc" => descending
                ? query.OrderByDescending(e => e.DueAtUtc).ThenBy(e => e.Id)
                : query.OrderBy(e => e.DueAtUtc).ThenBy(e => e.Id),
            "currencycode" or "currency" => descending
                ? query.OrderByDescending(e => e.CurrencyCode).ThenBy(e => e.Id)
                : query.OrderBy(e => e.CurrencyCode).ThenBy(e => e.Id),
            "createdat" => descending
                ? query.OrderByDescending(e => e.CreatedAt).ThenBy(e => e.Id)
                : query.OrderBy(e => e.CreatedAt).ThenBy(e => e.Id),
            _ => query
                .OrderByDescending(e => e.IssuedAtUtc)
                .ThenByDescending(e => e.CreatedAt)
                .ThenBy(e => e.Id),
        };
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
