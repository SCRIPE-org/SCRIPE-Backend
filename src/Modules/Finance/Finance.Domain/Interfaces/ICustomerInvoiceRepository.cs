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
        Guid? payerPartyId = null,
        IReadOnlyCollection<Guid>? accessibleFacilityResourceProfileIds = null,
        CancellationToken ct = default
    );

    Task<IReadOnlyList<Guid>> GetDistinctFacilityResourceProfileIdsAsync(
        CancellationToken ct = default
    );
}
