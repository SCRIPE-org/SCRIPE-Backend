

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

    /// <summary>
    /// VEN-01B: zeroes every quota limit for the tenant when a subscription is cancelled, revoked,
    /// suspended or expires. Counter rows are RETAINED — deleting them would read as "no quota
    /// provisioned" and silently restore unlimited use. Usage is untouched, so already-confirmed
    /// bookings stay valid and VEN-11's reset/reconciliation still have their history.
    /// </summary>
    Task RevokeAsync(Guid tenantId, CancellationToken ct = default);
}
