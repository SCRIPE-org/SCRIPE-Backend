namespace Core.Application.Abstractions;

/// <summary>
/// Core interface so the Dashboard (Identity module) can show subscription metrics
/// without importing Entitlements. Same pattern as <see cref="IFeatureChecker"/>.
/// Implemented by Entitlements module. Core provides a NoOp default.
/// </summary>
public interface ISubscriptionDashboardProvider
{
    /// <summary>
    /// Get subscription KPIs for the overview dashboard, optionally scoped to specific tenants.
    /// </summary>
    Task<SubscriptionKpiDto> GetKpisAsync(
        IReadOnlyCollection<Guid>? tenantIds = null,
        CancellationToken ct = default
    );
}

/// <summary>
/// Subscription KPI data for the main dashboard overview.
/// </summary>
public sealed record SubscriptionKpiDto(
    decimal TotalMrrUsd,
    int TotalActiveSubscriptions,
    int TrialSubscriptions
);

/// <summary>
/// Default NoOp implementation when Entitlements module is not deployed.
/// Returns zero values.
/// </summary>
public class NoOpSubscriptionDashboardProvider : ISubscriptionDashboardProvider
{
    public Task<SubscriptionKpiDto> GetKpisAsync(
        IReadOnlyCollection<Guid>? tenantIds = null,
        CancellationToken ct = default
    ) => Task.FromResult(new SubscriptionKpiDto(0m, 0, 0));
}
