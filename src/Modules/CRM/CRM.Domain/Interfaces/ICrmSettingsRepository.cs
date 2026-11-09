using CRM.Domain.Entities;

namespace CRM.Domain.Interfaces;

/// <summary>
/// Repository contract for managing tenant-wide CRM settings and per-user CRM preference overrides.
/// </summary>
public interface ICrmSettingsRepository
{
    /// <summary>
    /// Retrieves the tenant's CRM settings record, creating and persisting a canonical default if none exists yet.
    /// </summary>
    Task<CrmTenantSettings> GetOrCreateTenantSettingsAsync(
        Guid tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Retrieves the user's CRM preference overrides within the tenant, creating a default record if none exists yet.
    /// </summary>
    Task<CrmUserPreferenceSettings> GetOrCreateUserPreferencesAsync(
        Guid tenantId,
        Guid userId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Persists updates to the tenant's CRM settings.
    /// </summary>
    Task UpdateTenantSettingsAsync(CrmTenantSettings settings, CancellationToken ct = default);

    /// <summary>
    /// Persists updates to the user's CRM preference overrides.
    /// </summary>
    Task UpdateUserPreferencesAsync(
        CrmUserPreferenceSettings preferences,
        CancellationToken ct = default
    );
}
