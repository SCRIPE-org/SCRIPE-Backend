using Core.Domain.Abstractions;
using Finance.Domain.Entities;

namespace Finance.Domain.Interfaces;

/// <summary>
/// Represents the IRecordedPaymentRepository type.
/// </summary>
public interface IRecordedPaymentRepository : IRepository<RecordedPayment, Guid>
{
    Task<bool> PaymentNumberExistsAsync(string paymentNumber, CancellationToken ct = default);

    Task<RecordedPayment?> GetByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken ct = default
    );

    Task<(IReadOnlyList<RecordedPayment> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? reservationId = null,
        Guid? payerPartyId = null,
        IReadOnlyCollection<Guid>? accessibleFacilityResourceProfileIds = null,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<Guid>> GetDistinctFacilityResourceProfileIdsAsync(
        CancellationToken ct = default
    );
}
