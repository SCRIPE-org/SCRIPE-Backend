using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Repositories;

/// <summary>
/// Repository for customization system operations.
/// Handles SettingsAuditLog, SystemSettings, and admin settings queries.
/// </summary>
public class CustomizationRepository : ICustomizationRepository
{
    private readonly IdentityDbContext _dbContext;

    public CustomizationRepository(IdentityDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    // ─── Audit Log ──────────────────────────────────────

    public async Task AddAuditLogAsync(SettingsAuditLog entry, CancellationToken ct = default)
    {
        await _dbContext.SettingsAuditLogs.AddAsync(entry, ct);
    }

    public async Task<(IReadOnlyList<SettingsAuditLog> Items, int TotalCount)> GetAuditLogPagedAsync(
        Guid? tenantId,
        int page,
        int pageSize,
        CancellationToken ct = default
    )
    {
        var query = _dbContext.SettingsAuditLogs
            .Where(x => x.TenantId == tenantId) // null == null works in EF Core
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

    public async Task<SettingsAuditLog?> GetAuditLogByVersionAsync(
        Guid? tenantId,
        int versionNumber,
        CancellationToken ct = default
    )
    {
        return await _dbContext.SettingsAuditLogs
            .Where(x => x.TenantId == tenantId && x.VersionNumber == versionNumber)
            .AsNoTracking()
            .FirstOrDefaultAsync(ct);
    }

    // ─── System Settings (singleton) ────────────────────

    public async Task<SystemSettings?> GetSystemSettingsAsync(CancellationToken ct = default)
    {
        return await _dbContext.SystemSettings.FirstOrDefaultAsync(ct);
    }

    public async Task UpsertSystemSettingsAsync(SystemSettings settings, CancellationToken ct = default)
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
}
