using Core.Infrastructure.Persistence;
using Finance.Domain.Entities;
using Finance.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Finance.Infrastructure.Persistence.Repositories;

/// <summary>
/// Represents the RecordedPaymentRepository type.
/// </summary>
public sealed class RecordedPaymentRepository
    : Repository<RecordedPayment, Guid>,
        IRecordedPaymentRepository
{
    public RecordedPaymentRepository(FinanceDbContext context)
        : base(context) { }

    public Task<bool> PaymentNumberExistsAsync(
        string paymentNumber,
        CancellationToken ct = default
    ) => AsNoTracking().AnyAsync(e => e.PaymentNumber == paymentNumber, ct);

    public Task<RecordedPayment?> GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken ct = default
    ) => AsNoTracking().FirstOrDefaultAsync(e => e.IdempotencyKey == idempotencyKey, ct);

    public Task<(IReadOnlyList<RecordedPayment> Items, int TotalCount)> GetPagedAsync(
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

    public async Task<(IReadOnlyList<RecordedPayment> Items, int TotalCount)> GetPagedAsync(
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
            return (Array.Empty<RecordedPayment>(), total);

        var items = await ApplySort(query, sortBy, sortDirection)
            .Skip((int)offset)
            .Take(normalizedPageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task<IReadOnlyList<RecordedPayment>> GetBoundedMatchingAsync(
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
            .OrderByDescending(e => e.RecordedAtUtc)
            .ThenByDescending(e => e.CreatedAt)
            .ThenBy(e => e.Id)
            .Take(boundedMax)
            .ToListAsync(ct);
    }

    private IQueryable<RecordedPayment> BuildScopedQuery(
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

    private static IOrderedQueryable<RecordedPayment> ApplySort(
        IQueryable<RecordedPayment> query,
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
            "paymentnumber" => descending
                ? query.OrderByDescending(e => e.PaymentNumber).ThenBy(e => e.Id)
                : query.OrderBy(e => e.PaymentNumber).ThenBy(e => e.Id),
            "status" => descending
                ? query.OrderByDescending(e => e.Status).ThenBy(e => e.Id)
                : query.OrderBy(e => e.Status).ThenBy(e => e.Id),
            "method" => descending
                ? query.OrderByDescending(e => e.Method).ThenBy(e => e.Id)
                : query.OrderBy(e => e.Method).ThenBy(e => e.Id),
            "amount" or "totalamount" => descending
                ? query.OrderByDescending(e => e.Amount).ThenBy(e => e.Id)
                : query.OrderBy(e => e.Amount).ThenBy(e => e.Id),
            "allocatedamount" or "paidamount" => descending
                ? query.OrderByDescending(e => e.AllocatedAmount).ThenBy(e => e.Id)
                : query.OrderBy(e => e.AllocatedAmount).ThenBy(e => e.Id),
            "unallocatedamount" or "outstandingamount" => descending
                ? query
                    .OrderByDescending(e =>
                        (e.Amount - e.AllocatedAmount) > 0m ? (e.Amount - e.AllocatedAmount) : 0m
                    )
                    .ThenBy(e => e.Id)
                : query
                    .OrderBy(e =>
                        (e.Amount - e.AllocatedAmount) > 0m ? (e.Amount - e.AllocatedAmount) : 0m
                    )
                    .ThenBy(e => e.Id),
            "currencycode" or "currency" => descending
                ? query.OrderByDescending(e => e.CurrencyCode).ThenBy(e => e.Id)
                : query.OrderBy(e => e.CurrencyCode).ThenBy(e => e.Id),
            "recordedat" or "recordedatutc" or "issuedat" or "issuedatutc" => descending
                ? query.OrderByDescending(e => e.RecordedAtUtc).ThenBy(e => e.Id)
                : query.OrderBy(e => e.RecordedAtUtc).ThenBy(e => e.Id),
            "createdat" => descending
                ? query.OrderByDescending(e => e.CreatedAt).ThenBy(e => e.Id)
                : query.OrderBy(e => e.CreatedAt).ThenBy(e => e.Id),
            _ => query
                .OrderByDescending(e => e.RecordedAtUtc)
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
