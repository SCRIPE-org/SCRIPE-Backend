using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository for CommissionLedgerEntry — tracks post-billing commissions
/// earned from PayPal/Paymob user-to-tenant payments.
/// </summary>
public interface ICommissionLedgerRepository
{
    Task<CommissionLedgerEntry?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Get all Unbilled entries for a tenant (for invoice rollup).</summary>
    Task<IReadOnlyList<CommissionLedgerEntry>> GetUnbilledByTenantAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>Get all Unbilled entries across all tenants (for platform-level rollup job).</summary>
    Task<IReadOnlyList<CommissionLedgerEntry>> GetAllUnbilledAsync(CancellationToken ct = default);

    /// <summary>
    /// Get the total unbilled commission amount for a tenant in a specific currency.
    /// Used by threshold trigger: if total >= threshold → trigger early invoice.
    /// </summary>
    Task<decimal> GetTotalUnbilledAmountAsync(Guid tenantId, Core.Domain.Enums.Currency currency, CancellationToken ct = default);

    /// <summary>Get all entries belonging to a commission invoice.</summary>
    Task<IReadOnlyList<CommissionLedgerEntry>> GetByInvoiceAsync(Guid invoiceId, CancellationToken ct = default);

    /// <summary>Paginated query for admin ledger dashboard (cross-tenant).</summary>
    Task<(IReadOnlyList<CommissionLedgerEntry> Items, int TotalCount)> GetPagedAsync(
        Guid? tenantId, CommissionLedgerStatus? status, Core.Domain.Enums.PaymentGatewayType? gateway,
        DateTime? from, DateTime? to, int page, int pageSize, CancellationToken ct = default);

    Task AddAsync(CommissionLedgerEntry entry, CancellationToken ct = default);
    Task AddRangeAsync(IEnumerable<CommissionLedgerEntry> entries, CancellationToken ct = default);

    /// <summary>Mark all entries in a list as Invoiced (batch update).</summary>
    Task MarkAsInvoicedAsync(IEnumerable<Guid> entryIds, Guid invoiceId, CancellationToken ct = default);

    /// <summary>Mark all entries in a list as Paid (batch update).</summary>
    Task MarkAsPaidAsync(IEnumerable<Guid> entryIds, CancellationToken ct = default);

    /// <summary>Mark all entries in a list as Waived (batch update).</summary>
    Task MarkAsWaivedAsync(IEnumerable<Guid> entryIds, string? reason, CancellationToken ct = default);
}
