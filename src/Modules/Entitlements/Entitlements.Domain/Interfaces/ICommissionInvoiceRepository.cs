using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository for CommissionInvoice — monthly rollup invoices charged to tenants
/// for accumulated PayPal/Paymob commissions.
/// </summary>
public interface ICommissionInvoiceRepository
{
    Task<CommissionInvoice?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Gets a tracked invoice for trusted cross-tenant background processing.</summary>
    Task<CommissionInvoice?> GetForSystemChargeAsync(
        Guid id,
        CancellationToken cancellationToken = default
    );

    /// <summary>Get all commission invoices for a tenant (paginated).</summary>
    Task<(IReadOnlyList<CommissionInvoice> Items, int TotalCount)> GetByTenantAsync(
        Guid tenantId,
        CommissionInvoiceStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default
    );

    /// <summary>Paginated admin view — cross-tenant, filterable by status.</summary>
    Task<(IReadOnlyList<CommissionInvoice> Items, int TotalCount)> GetPagedAsync(
        Guid? tenantId,
        CommissionInvoiceStatus? status,
        DateTime? from,
        DateTime? endDate,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Find Pending invoices that are past DueDate and have remaining retries.
    /// Used by CommissionAutoChargeJob.
    /// </summary>
    Task<IReadOnlyList<CommissionInvoice>> GetPendingForRetryAsync(
        int maxAttempts,
        CancellationToken cancellationToken = default
    );

    /// <summary>Get admin summary stats (unbilled total, pending count, overdue count, collected this month).</summary>
    Task<CommissionDashboardSummary> GetDashboardSummaryAsync(
        CancellationToken cancellationToken = default
    );

    Task AddAsync(CommissionInvoice invoice, CancellationToken cancellationToken = default);
    void Update(CommissionInvoice invoice);

    /// <summary>Get next sequence number atomically (DB-level sequence/identity).</summary>
    Task<int> GetNextSequenceNumberAsync(CancellationToken cancellationToken = default);
}

/// <summary>Summary stats for the platform commission dashboard.</summary>
/// <summary>
/// Represents the CommissionDashboardSummary type.
/// </summary>
public record CommissionDashboardSummary(
    decimal TotalUnbilledUsd,
    int PendingInvoiceCount,
    decimal TotalPendingUsd,
    int OverdueInvoiceCount,
    decimal TotalOverdueUsd,
    decimal CollectedThisMonthUsd
);
