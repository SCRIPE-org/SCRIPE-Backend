using Core.Infrastructure.Persistence;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CustomFields.Infrastructure.Persistence.Repositories;

/// <summary>
/// Repository implementation for tracking custom field ciphertext rewrap migration sessions.
/// </summary>
public class MigrationSessionRepository
    : Repository<CustomFieldMigrationSession, Guid>,
        IMigrationSessionRepository
{
    public MigrationSessionRepository(CustomFieldsDbContext context)
        : base(context) { }

    public async Task<CustomFieldMigrationSession?> GetActiveSessionAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await AsQueryableIgnoreFilters()
            .Where(s =>
                s.TenantId == tenantId
                && (
                    s.Status == MigrationSessionStatus.Running
                    || s.Status == MigrationSessionStatus.Pending
                )
            )
            .OrderByDescending(s => s.StartedAt ?? s.CreatedAt)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<CustomFieldMigrationSession?> GetActivePlatformSessionAsync(
        CancellationToken ct = default
    )
    {
        return await AsQueryableIgnoreFilters()
            .Where(s =>
                s.TenantId == null
                && (
                    s.Status == MigrationSessionStatus.Running
                    || s.Status == MigrationSessionStatus.Pending
                )
            )
            .OrderByDescending(s => s.StartedAt ?? s.CreatedAt)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<(
        IReadOnlyList<CustomFieldMigrationSession> Items,
        int TotalCount
    )> GetPagedSessionsAsync(Guid? tenantId, int page, int pageSize, CancellationToken ct = default)
    {
        var query = AsQueryableIgnoreFilters();

        if (tenantId.HasValue)
        {
            query = query.Where(s => s.TenantId == tenantId.Value);
        }

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(s => s.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }
}
