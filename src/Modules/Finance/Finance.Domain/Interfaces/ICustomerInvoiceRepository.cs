using Core.Domain.Abstractions;
using Finance.Domain.Entities;

namespace Finance.Domain.Interfaces;

/// <summary>
/// Represents the ICustomerInvoiceRepository type.
/// </summary>
public interface ICustomerInvoiceRepository : IRepository<CustomerInvoice, Guid>
{
    Task<bool> InvoiceNumberExistsAsync(string invoiceNumber, CancellationToken ct = default);

    Task<CustomerInvoice?> GetByReservationIdAsync(
        Guid reservationId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Explicit system-consumer lookup for an outbox event that already carries a trusted tenant
    /// id. Normal operator reads must continue through the tenant-filtered method above.
    /// </summary>
    Task<CustomerInvoice?> GetByReservationIdForTenantAsync(
        Guid tenantId,
        Guid reservationId,
        CancellationToken ct = default
    );

    Task<CustomerInvoice?> GetBySourceReferenceAsync(
        Guid tenantId,
        string sourceReference,
        CancellationToken ct = default
    );

    Task<CustomerInvoice?> GetByInvoiceNumberAsync(
        Guid tenantId,
        string invoiceNumber,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<CustomerInvoice>> GetBySourceReferencesAsync(
        Guid tenantId,
        IReadOnlyCollection<string> sourceReferences,
        CancellationToken ct = default
    );

    Task<(IReadOnlyList<CustomerInvoice> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? reservationId = null,
        Guid? payerContactId = null,
        IReadOnlyCollection<Guid>? accessibleFacilityResourceProfileIds = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// Returns a paged, server-sorted list of scoped customer invoices using allowlisted column keys.
    /// </summary>
    Task<(IReadOnlyList<CustomerInvoice> Items, int TotalCount)> GetPagedAsync(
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
    /// Returns up to <paramref name="maxRows"/> matching customer invoices for cross-page
    /// cross-module display-name sorting.
    /// </summary>
    Task<IReadOnlyList<CustomerInvoice>> GetBoundedMatchingAsync(
        Guid? reservationId,
        Guid? payerContactId,
        IReadOnlyCollection<Guid>? accessibleFacilityResourceProfileIds,
        int maxRows,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyList<CustomerInvoice>>(Array.Empty<CustomerInvoice>());

    Task<IReadOnlyList<Guid>> GetDistinctFacilityResourceProfileIdsAsync(
        CancellationToken ct = default
    );

    Task<FinanceScopeCandidates> GetDistinctScopeCandidatesAsync(CancellationToken ct = default) =>
        Task.FromResult(new FinanceScopeCandidates([], [], [], []));

    Task<(IReadOnlyList<CustomerInvoice> Items, int TotalCount)> GetScopedPagedAsync(
        int page,
        int pageSize,
        Guid? reservationId,
        Guid? payerContactId,
        FinanceScopeQueryFilter scope,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) =>
        Task.FromResult<(IReadOnlyList<CustomerInvoice>, int)>((Array.Empty<CustomerInvoice>(), 0));

    Task<IReadOnlyList<CustomerInvoice>> GetScopedBoundedMatchingAsync(
        Guid? reservationId,
        Guid? payerContactId,
        FinanceScopeQueryFilter scope,
        int maxRows,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyList<CustomerInvoice>>(Array.Empty<CustomerInvoice>());
}
