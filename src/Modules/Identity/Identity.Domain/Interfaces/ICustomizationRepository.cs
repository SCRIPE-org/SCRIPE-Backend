using Core.Domain.Entities;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Repository for customization system operations:
/// - SettingsAuditLog (append-only)
/// - SystemSettings (singleton)
/// - Admin.AdminSettingsJson
/// </summary>
public interface ICustomizationRepository
{
    // ─── Audit Log ──────────────────────────────────────

    /// <summary>
    /// Append an audit log entry. Cannot be modified or deleted.
    /// </summary>
    Task AddAuditLogAsync(SettingsAuditLog entry, CancellationToken ct = default);

    /// <summary>
    /// Stages an immutable security audit event into the owning database context's transactional outbox
    /// so audit delivery commits atomically with the security policy mutation.
    /// </summary>
    Task StageAuditOutboxAsync(AuditLog auditLog, CancellationToken ct = default);

    /// <summary>
    /// Get paginated audit log entries for a tenant (or system-level if null), newest first.
    /// </summary>
    Task<(IReadOnlyList<SettingsAuditLog> Items, int TotalCount)> GetAuditLogPagedAsync(
        Guid? tenantId,
        int page,
        int pageSize,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get a specific audit log entry by version number for rollback.
    /// </summary>
    Task<SettingsAuditLog?> GetAuditLogByVersionAsync(
        Guid? tenantId,
        int versionNumber,
        CancellationToken ct = default
    );

    // ─── System Settings (singleton) ────────────────────

    /// <summary>
    /// Get the singleton system settings row. Returns null if not yet created.
    /// </summary>
    Task<SystemSettings?> GetSystemSettingsAsync(CancellationToken ct = default);

    /// <summary>
    /// Create or update the singleton system settings.
    /// </summary>
    Task UpsertSystemSettingsAsync(SystemSettings settings, CancellationToken ct = default);

    // ─── Dashboard Presets ──────────────────────────────

    /// <summary>
    /// Get all active dashboard presets visible to the given tenant
    /// (system presets + tenant-owned presets).
    /// </summary>
    Task<IReadOnlyList<DashboardPreset>> GetDashboardPresetsAsync(
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Get a dashboard preset by ID.
    /// </summary>
    Task<DashboardPreset?> GetDashboardPresetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Add a new dashboard preset.
    /// </summary>
    Task AddDashboardPresetAsync(DashboardPreset preset, CancellationToken ct = default);

    /// <summary>
    /// Delete a dashboard preset.
    /// </summary>
    void DeleteDashboardPreset(DashboardPreset preset);

    /// <summary>
    /// Count the tenant-owned presets (for quota check).
    /// </summary>
    Task<int> CountTenantPresetsAsync(Guid tenantId, CancellationToken ct = default);
}
