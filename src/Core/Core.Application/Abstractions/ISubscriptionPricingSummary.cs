namespace Core.Application.Abstractions;

/// <summary>
/// Core interface for reading subscription pricing info.
/// Defined in Core so Identity can consume it without importing Entitlements.
/// Implemented by Entitlements module. Core provides a NoOp default.
/// Same pattern as <see cref="IFeatureChecker"/>.
/// </summary>
public interface ISubscriptionPricingSummary
{
    /// <summary>
    /// Get pricing summary for a single tenant.
    /// </summary>
    Task<TenantPricingSummaryDto?> GetForTenantAsync(Guid tenantId, CancellationToken ct = default);

    /// <summary>
    /// Get pricing summaries for multiple tenants in a single round-trip (avoids N+1).
    /// </summary>
    Task<Dictionary<Guid, TenantPricingSummaryDto>> GetForTenantsAsync(
        IEnumerable<Guid> tenantIds,
        CancellationToken ct = default
    );
}

/// <summary>
/// Lightweight DTO for tenant subscription pricing.
/// Defined in Core so no Entitlements dependency is needed.
/// </summary>
public sealed record TenantPricingSummaryDto(
    string? SubscriptionCurrency,
    decimal? TotalAmount,
    decimal? TotalAmountUsd,
    string? BillingCycle,
    string? SubscriptionStatus,
    DateTime? SubscriptionEndDate,
    bool HasOverrideAdjustments
);

/// <summary>
/// Default NoOp implementation when Entitlements module is not deployed.
/// Returns null for all tenants (no pricing info available).
/// </summary>
public class NoOpSubscriptionPricingSummary : ISubscriptionPricingSummary
{
    public Task<TenantPricingSummaryDto?> GetForTenantAsync(Guid tenantId, CancellationToken ct) =>
        Task.FromResult<TenantPricingSummaryDto?>(null);

    public Task<Dictionary<Guid, TenantPricingSummaryDto>> GetForTenantsAsync(
        IEnumerable<Guid> tenantIds,
        CancellationToken ct
    ) => Task.FromResult(new Dictionary<Guid, TenantPricingSummaryDto>());
}
