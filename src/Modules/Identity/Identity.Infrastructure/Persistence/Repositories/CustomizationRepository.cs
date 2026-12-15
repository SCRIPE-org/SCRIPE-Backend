using System.Text.Json;
using Core.Domain.Entities;
using Core.Domain.Events;
using Core.Infrastructure.Outbox;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Repository for customization system operations.
/// Handles SettingsAuditLog, SystemSettings, and DashboardPreset queries.
/// </summary>
public class CustomizationRepository : ICustomizationRepository
{
    private static readonly JsonSerializerOptions OutboxJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };

    private readonly IdentityDbContext _dbContext;

    /// <summary>
    /// Initializes a new instance of <see cref="CustomizationRepository"/>.
    /// </summary>
    public CustomizationRepository(IdentityDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    // ─── Audit Log ──────────────────────────────────────

    /// <inheritdoc />
    public async Task AddAuditLogAsync(SettingsAuditLog entry, CancellationToken ct = default)
    {
        await _dbContext.SettingsAuditLogs.AddAsync(entry, ct);
    }

    /// <inheritdoc />
    public async Task StageAuditOutboxAsync(AuditLog auditLog, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(auditLog);
        if (auditLog.Id == Guid.Empty)
        {
            auditLog.Id = Guid.NewGuid();
        }

        var auditEvent = new EntityChangeAuditCommittedEvent(
            auditLog.Id,
            auditLog.Timestamp,
            auditLog
        );

        await _dbContext.OutboxMessages.AddAsync(
            new OutboxMessage
            {
                Id = auditEvent.EventId,
                Type = typeof(EntityChangeAuditCommittedEvent).AssemblyQualifiedName
                    ?? typeof(EntityChangeAuditCommittedEvent).FullName!,
                Content = JsonSerializer.Serialize(
                    auditEvent,
                    typeof(EntityChangeAuditCommittedEvent),
                    OutboxJsonOptions
                ),
                OccurredOn = auditEvent.OccurredOn,
                ProcessedOn = null,
                RetryCount = 0,
                Error = null,
            },
            ct
        );
    }

    /// <inheritdoc />
    public async Task<(
        IReadOnlyList<SettingsAuditLog> Items,
        int TotalCount
    )> GetAuditLogPagedAsync(Guid? tenantId, int page, int pageSize, CancellationToken ct = default)
    {
        var query = _dbContext
            .SettingsAuditLogs.Where(x => x.TenantId == tenantId) // null == null works in EF Core
            .OrderByDescending(x => x.ChangedAt);

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Include(x => x.ChangedByAdmin)
            .AsNoTracking()
            .ToListAsync(ct);

        return (items, totalCount);
    }

    /// <inheritdoc />
    public async Task<SettingsAuditLog?> GetAuditLogByVersionAsync(
        Guid? tenantId,
        int versionNumber,
        CancellationToken ct = default
    )
    {
        return await _dbContext
            .SettingsAuditLogs.Where(x =>
                x.TenantId == tenantId
                && x.VersionNumber == versionNumber
                && (x.ChangeType == "publish" || x.ChangeType == "rollback")
            )
            .OrderByDescending(x => x.ChangedAt)
            .AsNoTracking()
            .FirstOrDefaultAsync(ct);
    }

    // ─── System Settings (singleton) ────────────────────

    /// <inheritdoc />
    public async Task<SystemSettings?> GetSystemSettingsAsync(CancellationToken ct = default)
    {
        return await _dbContext.SystemSettings.FirstOrDefaultAsync(ct);
    }

    /// <inheritdoc />
    public async Task UpsertSystemSettingsAsync(
        SystemSettings settings,
        CancellationToken ct = default
    )
    {
        var existing = await _dbContext.SystemSettings.FirstOrDefaultAsync(ct);
        if (existing == null)
        {
            await _dbContext.SystemSettings.AddAsync(settings, ct);
        }
        else
        {
            existing.DefaultThemeJson = settings.DefaultThemeJson;
            existing.LayoutCatalogJson = settings.LayoutCatalogJson;
            existing.SlotRegistryJson = settings.SlotRegistryJson;
            _dbContext.SystemSettings.Update(existing);
        }
    }

    // ─── Dashboard Presets ──────────────────────────────

    /// <inheritdoc />
    public async Task<IReadOnlyList<DashboardPreset>> GetDashboardPresetsAsync(
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        // Return system presets + tenant-owned presets (if tenant is specified)
        return await _dbContext
            .DashboardPresets.Where(p =>
                !p.IsDeleted && p.IsActive && (p.IsSystem || p.TenantId == tenantId)
            )
            .OrderBy(p => p.DisplayOrder)
            .ThenBy(p => p.Name)
            .AsNoTracking()
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<DashboardPreset?> GetDashboardPresetByIdAsync(
        Guid id,
        CancellationToken ct = default
    )
    {
        return await _dbContext.DashboardPresets.FirstOrDefaultAsync(
            p => p.Id == id && !p.IsDeleted,
            ct
        );
    }

    /// <inheritdoc />
    public async Task AddDashboardPresetAsync(
        DashboardPreset preset,
        CancellationToken ct = default
    )
    {
        await _dbContext.DashboardPresets.AddAsync(preset, ct);
    }

    /// <inheritdoc />
    public void DeleteDashboardPreset(DashboardPreset preset)
    {
        // Soft delete via AuditableEntity
        preset.IsDeleted = true;
        preset.DeletedAt = DateTime.UtcNow;
        _dbContext.DashboardPresets.Update(preset);
    }

    /// <inheritdoc />
    public async Task<int> CountTenantPresetsAsync(Guid tenantId, CancellationToken ct = default)
    {
        return await _dbContext
            .DashboardPresets.AsNoTracking()
            .CountAsync(p => p.TenantId == tenantId && !p.IsDeleted && !p.IsSystem, ct);
    }
}
