using Entitlements.Domain.Entities;

namespace Entitlements.Domain.Interfaces;

/// <summary>
/// Repository for platform commission records.
/// </summary>
public interface IPlatformCommissionRepository
{
    /// <summary>Get a commission by its entity ID.</summary>
    Task<PlatformCommission?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Get a commission by Stripe PaymentIntent ID (idempotency check).</summary>
    Task<PlatformCommission?> GetByPaymentIntentIdAsync(
        string paymentIntentId,
        CancellationToken ct = default
    );

    /// <summary>Create a new commission record.</summary>
    Task<PlatformCommission> AddAsync(
        PlatformCommission commission,
        CancellationToken ct = default
    );

    /// <summary>Update an existing commission record.</summary>
    void Update(PlatformCommission commission);

    /// <summary>Get paginated commissions for a specific tenant.</summary>
    Task<(IReadOnlyList<PlatformCommission> Items, int TotalCount)> GetByTenantIdPagedAsync(
        Guid tenantId,
        int page,
        int pageSize,
        CommissionStatus? status = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        CancellationToken ct = default
    );

    /// <summary>Get paginated commissions across all tenants (platform dashboard).</summary>
    Task<(IReadOnlyList<PlatformCommission> Items, int TotalCount)> GetAllPagedAsync(
        int page,
        int pageSize,
        CommissionStatus? status = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        CancellationToken ct = default
    );

    /// <summary>Get aggregate commission stats for a tenant (total earned, total refunded).</summary>
    Task<(decimal TotalCommission, decimal TotalRefunded, int TotalCount)> GetTenantStatsAsync(
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>Get platform-wide commission stats (MRR, total earned).</summary>
    Task<(
        decimal TotalCommission,
        decimal TotalRefunded,
        decimal TotalPending,
        int TotalCount,
        int ActiveTenants
    )> GetPlatformStatsAsync(CancellationToken ct = default);

    /// <summary>Get commission trends grouped by day for a given period.</summary>
    Task<IReadOnlyList<(DateTime Date, decimal Amount, int Count)>> GetDailyTrendsAsync(
        int days,
        Guid? tenantId = null,
        CancellationToken ct = default
    );

    /// <summary>Get top tenants by commission revenue.</summary>
    Task<
        IReadOnlyList<(Guid TenantId, decimal TotalCommission, int TransactionCount)>
    > GetTopTenantsAsync(int top, DateTime? fromDate = null, CancellationToken ct = default);
}
