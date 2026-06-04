using Core.Application.Abstractions;

namespace Core.Infrastructure.Features;

/// <summary>
/// No-op feature checker — all features enabled, all limits unlimited.
/// Used when the Entitlements module is not deployed.
/// Entitlements module will register its own implementation to override this.
/// </summary>
public class NoOpFeatureChecker : IFeatureChecker
{
    /// <inheritdoc />
    public Task<bool> IsEnabledAsync(
        Guid tenantId,
        string featureName,
        CancellationToken ct = default
    ) => Task.FromResult(true);

    /// <inheritdoc />
    public Task<int> GetLimitAsync(
        Guid tenantId,
        string featureName,
        CancellationToken ct = default
    ) => Task.FromResult(-1); // -1 = unlimited (no limit enforced)

    /// <inheritdoc />
    public Task<int> GetTenantTierLevelAsync(
        Guid tenantId,
        CancellationToken ct = default
    ) => Task.FromResult(0); // 0 = free tier (no Entitlements module)
}
