using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finance.Infrastructure.Persistence.Repositories;

public sealed partial class CustomerInvoiceRepository
{
    public Task<(IReadOnlyList<CustomerInvoice> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? reservationId = null,
        Guid? payerContactId = null,
        IReadOnlyCollection<Guid>? accessibleFacilityResourceProfileIds = null,
        CancellationToken ct = default
    ) =>
        GetPagedAsync(
            page,
            pageSize,
            reservationId,
            payerContactId,
            accessibleFacilityResourceProfileIds,
            sortBy: null,
            sortDirection: null,
            ct
        );

    public Task<(IReadOnlyList<CustomerInvoice> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? reservationId,
        Guid? payerContactId,
        IReadOnlyCollection<Guid>? accessibleFacilityResourceProfileIds,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) =>
        GetScopedPagedAsync(
            page,
            pageSize,
            reservationId,
            payerContactId,
            ToLegacyScopeFilter(accessibleFacilityResourceProfileIds),
            sortBy,
            sortDirection,
            ct
        );

    public Task<IReadOnlyList<CustomerInvoice>> GetBoundedMatchingAsync(
        Guid? reservationId,
        Guid? payerContactId,
        IReadOnlyCollection<Guid>? accessibleFacilityResourceProfileIds,
        int maxRows,
        CancellationToken ct = default
    ) =>
        GetScopedBoundedMatchingAsync(
            reservationId,
            payerContactId,
            ToLegacyScopeFilter(accessibleFacilityResourceProfileIds),
            maxRows,
            ct
        );

    public async Task<(IReadOnlyList<CustomerInvoice> Items, int TotalCount)> GetScopedPagedAsync(
        int page,
        int pageSize,
        Guid? reservationId,
        Guid? payerContactId,
        FinanceScopeQueryFilter scope,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    )
    {
        var query = BuildScopedQuery(reservationId, payerContactId, scope);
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

    public async Task<IReadOnlyList<CustomerInvoice>> GetScopedBoundedMatchingAsync(
        Guid? reservationId,
        Guid? payerContactId,
        FinanceScopeQueryFilter scope,
        int maxRows,
        CancellationToken ct = default
    )
    {
        var boundedMax = Math.Clamp(maxRows, 1, 1000);
        return await BuildScopedQuery(reservationId, payerContactId, scope)
            .OrderByDescending(e => e.IssuedAtUtc)
            .ThenByDescending(e => e.CreatedAt)
            .ThenBy(e => e.Id)
            .Take(boundedMax)
            .ToListAsync(ct);
    }

    private IQueryable<CustomerInvoice> BuildScopedQuery(
        Guid? reservationId,
        Guid? payerContactId,
        FinanceScopeQueryFilter scope
    )
    {
        var query = AsNoTracking().Where(e => !e.IsDeleted);

        if (reservationId.HasValue)
            query = query.Where(e => e.ReservationId == reservationId.Value);

        if (payerContactId.HasValue)
            query = query.Where(e => e.PayerContactId == payerContactId.Value);

        return query.ApplyInvoiceScope(_financeContext, scope);
    }

    private static FinanceScopeQueryFilter ToLegacyScopeFilter(
        IReadOnlyCollection<Guid>? accessibleProfileIds
    ) =>
        accessibleProfileIds is null
            ? new FinanceScopeQueryFilter(true, [], [], [], [], [])
            : new FinanceScopeQueryFilter(false, [], [], [], accessibleProfileIds, []);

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
}
