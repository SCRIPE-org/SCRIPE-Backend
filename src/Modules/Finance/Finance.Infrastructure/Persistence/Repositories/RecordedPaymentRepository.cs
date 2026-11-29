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

    public async Task<(IReadOnlyList<RecordedPayment> Items, int TotalCount)> GetPagedAsync(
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
            return (Array.Empty<RecordedPayment>(), total);

        var items = await query
            .OrderByDescending(e => e.RecordedAtUtc)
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
