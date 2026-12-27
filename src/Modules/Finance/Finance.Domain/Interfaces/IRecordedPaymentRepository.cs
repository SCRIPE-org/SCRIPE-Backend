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
        Guid? payerContactId = null,
        IReadOnlyCollection<Guid>? accessibleFacilityResourceProfileIds = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Returns a paged, server-sorted list of scoped recorded payments using allowlisted column keys.
    /// </summary>
    Task<(IReadOnlyList<RecordedPayment> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? reservationId,
        Guid? payerContactId,
        IReadOnlyCollection<Guid>? accessibleFacilityResourceProfileIds,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) =>
        GetPagedAsync(
            page,
            pageSize,
            reservationId,
            payerContactId,
            accessibleFacilityResourceProfileIds,
            ct
        );

    /// <summary>
    /// Returns up to <paramref name="maxRows"/> matching recorded payments for cross-page
    /// cross-module display-name sorting.
    /// </summary>
    Task<IReadOnlyList<RecordedPayment>> GetBoundedMatchingAsync(
        Guid? reservationId,
        Guid? payerContactId,
        IReadOnlyCollection<Guid>? accessibleFacilityResourceProfileIds,
        int maxRows,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyList<RecordedPayment>>(Array.Empty<RecordedPayment>());

    Task<IReadOnlyList<Guid>> GetDistinctFacilityResourceProfileIdsAsync(
        CancellationToken ct = default
    );

    Task<FinanceScopeCandidates> GetDistinctScopeCandidatesAsync(CancellationToken ct = default) =>
        Task.FromResult(new FinanceScopeCandidates([], [], [], []));

    Task<(IReadOnlyList<RecordedPayment> Items, int TotalCount)> GetScopedPagedAsync(
        int page,
        int pageSize,
        Guid? reservationId,
        Guid? payerContactId,
        FinanceScopeQueryFilter scope,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) =>
        Task.FromResult<(IReadOnlyList<RecordedPayment>, int)>((Array.Empty<RecordedPayment>(), 0));

    Task<IReadOnlyList<RecordedPayment>> GetScopedBoundedMatchingAsync(
        Guid? reservationId,
        Guid? payerContactId,
        FinanceScopeQueryFilter scope,
        int maxRows,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyList<RecordedPayment>>(Array.Empty<RecordedPayment>());
}
