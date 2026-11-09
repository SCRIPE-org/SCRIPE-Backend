using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository for CommissionLedgerEntry — tracks post-billing commissions
/// earned from PayPal/Paymob user-to-tenant payments.
/// </summary>
public interface ICommissionLedgerRepository
{
    Task<CommissionLedgerEntry?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default
    );

    /// <summary>Get all Unbilled entries for a tenant (for invoice rollup).</summary>
    Task<IReadOnlyList<CommissionLedgerEntry>> GetUnbilledByTenantAsync(
        Guid tenantId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Get all Unbilled entries across all tenants (for platform-level rollup job).</summary>
    Task<IReadOnlyList<CommissionLedgerEntry>> GetAllUnbilledAsync(
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Get the total unbilled commission amount for a tenant in a specific currency.
    /// Used by threshold trigger: if total >= threshold → trigger early invoice.
    /// </summary>
    Task<decimal> GetTotalUnbilledAmountAsync(
        Guid tenantId,
        Core.Domain.Enums.Currency currency,
        CancellationToken cancellationToken = default
    );

    /// <summary>Get all entries belonging to a commission invoice.</summary>
    Task<IReadOnlyList<CommissionLedgerEntry>> GetByInvoiceAsync(
        Guid invoiceId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Paginated query for admin ledger dashboard (cross-tenant).</summary>
    Task<(IReadOnlyList<CommissionLedgerEntry> Items, int TotalCount)> GetPagedAsync(
        Guid? tenantId,
        CommissionLedgerStatus? status,
        Core.Domain.Enums.PaymentGatewayType? gateway,
        DateTime? from,
        DateTime? endDate,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default
    );

    Task AddAsync(CommissionLedgerEntry entry, CancellationToken cancellationToken = default);
    Task AddRangeAsync(
        IEnumerable<CommissionLedgerEntry> entries,
        CancellationToken cancellationToken = default
    );

    /// <summary>Atomically claims still-unbilled entries and returns affected row count.</summary>
    Task<int> MarkAsInvoicedAsync(
        IEnumerable<Guid> entryIds,
        Guid invoiceId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Mark all entries in a list as Paid (batch update).</summary>
    Task MarkAsPaidAsync(IEnumerable<Guid> entryIds, CancellationToken cancellationToken = default);

    /// <summary>Mark all entries in a list as Waived (batch update).</summary>
    Task MarkAsWaivedAsync(
        IEnumerable<Guid> entryIds,
        string? reason,
        CancellationToken cancellationToken = default
    );
}
