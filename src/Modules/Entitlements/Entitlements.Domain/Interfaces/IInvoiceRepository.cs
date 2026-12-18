using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// SQL-aggregated commercial paid invoice totals for platform billing dashboards.
/// </summary>
public sealed record PaidCommercialRevenueSummary(
    decimal TotalRevenue,
    IReadOnlyDictionary<string, decimal> MonthlyRevenueByYearMonth
);

/// <summary>
/// Invoice repository interface.
/// </summary>
public interface IInvoiceRepository
{
    /// <summary>Get an invoice by ID (with line items and transactions).</summary>
    Task<Invoice?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Get all invoices for a tenant.</summary>
    Task<IReadOnlyList<Invoice>> GetByTenantAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>Get all invoices for a specific subscription.</summary>
    Task<IReadOnlyList<Invoice>> GetBySubscriptionAsync(
        Guid subscriptionId,
        CancellationToken ct = default
    );

    /// <summary>Get an invoice by its Stripe invoice ID (for webhook deduplication).</summary>
    Task<Invoice?> GetByStripeInvoiceIdAsync(
        string stripeInvoiceId,
        CancellationToken ct = default
    );

    /// <summary>Get an invoice by its invoice number.</summary>
    Task<Invoice?> GetByInvoiceNumberAsync(string invoiceNumber, CancellationToken ct = default);

    /// <summary>Get all overdue invoices (for dunning/notification jobs).</summary>
    Task<IReadOnlyList<Invoice>> GetOverdueInvoicesAsync(
        DateTime asOfUtc,
        CancellationToken ct = default
    );

    /// <summary>Get paginated invoices for a tenant, optionally filtered by status.</summary>
    Task<(IReadOnlyList<Invoice> Items, int TotalCount)> GetPagedByTenantAsync(
        Guid? tenantId,
        string? status,
        int page,
        int pageSize,
        CancellationToken ct = default
    );

    /// <summary>Get the next invoice sequence number for auto-numbering.</summary>
    Task<int> GetNextSequenceNumberAsync(CancellationToken ct = default);

    /// <summary>Add a new invoice.</summary>
    Task AddAsync(Invoice invoice, CancellationToken ct = default);

    /// <summary>
    /// Computes total paid revenue and monthly paid sums excluding <paramref name="excludedTenantIds"/>
    /// at the SQL layer. Returns <see langword="null"/> only on default/unconfigured test doubles.
    /// </summary>
    Task<PaidCommercialRevenueSummary?> GetPaidCommercialRevenueSummaryAsync(
        IReadOnlyCollection<Guid> excludedTenantIds,
        DateTime trendStartUtc,
        CancellationToken ct = default
    ) => Task.FromResult<PaidCommercialRevenueSummary?>(null);
}
