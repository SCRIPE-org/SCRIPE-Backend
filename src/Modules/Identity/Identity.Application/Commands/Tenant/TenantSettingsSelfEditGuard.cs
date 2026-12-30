using Identity.Domain.Entities;

namespace Identity.Application.Commands.Tenant;

/// <summary>
/// Policy guard for tenant-settings writes. Quota and audit-retention controls are platform /
/// ancestor-owned: a tenant principal editing ITS OWN settings must not be able to raise its own
/// quotas or weaken its own audit trail. Values that equal the stored value are tolerated so that
/// a full-form save by a tenant user keeps working.
/// </summary>
internal static class TenantSettingsSelfEditGuard
{
    /// <summary>
    /// Returns true when the request attempts to CHANGE a platform-owned field.
    /// </summary>
    public static bool ChangesPlatformOwnedFields(
        TenantSettings? current,
        int? maxUsers,
        int? maxRoles,
        int? maxSubTenants,
        bool? auditEnabled,
        int? auditRetentionDays
    )
    {
        var baseline = current ?? new TenantSettings();
        return (maxUsers.HasValue && maxUsers.Value != baseline.MaxUsers)
            || (maxRoles.HasValue && maxRoles.Value != baseline.MaxRoles)
            || (maxSubTenants.HasValue && maxSubTenants.Value != baseline.MaxSubTenants)
            || (auditEnabled.HasValue && auditEnabled.Value != baseline.AuditEnabled)
            || (
                auditRetentionDays.HasValue
                && auditRetentionDays.Value != baseline.AuditRetentionDays
            );
    }
}
