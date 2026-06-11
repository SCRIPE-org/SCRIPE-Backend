

namespace Entitlements.Application.Abstractions;

/// <summary>
/// Provisions QuotaCounter rows when a subscription is assigned or changed.
/// Reads edition features (MaxAdmins, TotalAdminPool, AdminPoolMode, etc.)
/// and upserts QuotaCounter rows with the correct Max, PoolRootTenantId, and PoolMax.
/// </summary>
public interface IQuotaCounterProvisioner
{
    /// <summary>
    /// Provisions or updates QuotaCounter rows for a tenant based on the edition's effective features.
    /// Called after a subscription is assigned/changed via SubscriptionChangedEvent.
    /// </summary>
    Task ProvisionAsync(
        Guid tenantId,
        Dictionary<string, string> effectiveFeatures,
        Guid? parentTenantId,
        CancellationToken ct = default
    );
}
