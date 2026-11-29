using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// PaymentTransaction repository interface.
/// </summary>
public interface IPaymentTransactionRepository
{
    /// <summary>Get a transaction by ID.</summary>
    Task<PaymentTransaction?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Get all transactions for an invoice.</summary>
    Task<IReadOnlyList<PaymentTransaction>> GetByInvoiceAsync(
        Guid invoiceId,
        CancellationToken ct = default
    );

    /// <summary>Get all transactions for a tenant (across all invoices).</summary>
    Task<IReadOnlyList<PaymentTransaction>> GetByTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>Get a transaction by its gateway transaction ID (for webhook deduplication).</summary>
    Task<PaymentTransaction?> GetByGatewayTransactionIdAsync(
        string gatewayTransactionId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get paginated transactions for a tenant (server-side pagination via IQueryable).
    /// Returns (items, totalCount) for efficient paging without loading all rows.
    /// Pass null tenantId for cross-tenant (super-admin) queries.
    /// </summary>
    Task<(IReadOnlyList<PaymentTransaction> Items, int TotalCount)> GetPagedByTenantAsync(
        Guid? tenantId,
        int page,
        int pageSize,
        CancellationToken ct = default
    );

    /// <summary>Add a new payment transaction.</summary>
    Task AddAsync(PaymentTransaction transaction, CancellationToken ct = default);
}
