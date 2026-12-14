using Core.Application.Authorization;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CRM.Infrastructure.Services;

/// <summary>
/// Request-scoped memoization caches for <see cref="CrmRecordVisibilityPolicy"/>.
/// Eliminates duplicate EF Core queries and cross-module reader calls across multi-entity
/// evaluations within a single scoped request while keeping DbContext operations sequential.
/// </summary>
public sealed partial class CrmRecordVisibilityPolicy
{
    private sealed record TimedCacheEntry<T>(T Value, DateTime FloorUtc);

    private readonly Dictionary<Guid, CrmTenantSettings?> _tenantSettingsCache = new();
    private readonly Dictionary<Guid, HashSet<Guid>> _restrictedPipelineIdsCache = new();
    private readonly Dictionary<
        (Guid TenantId, Guid CallerUserId),
        TimedCacheEntry<IReadOnlyList<CrmRecordManagerGrant>>
    > _managerGrantsCache = new();
    private readonly Dictionary<
        (Guid TenantId, Guid CallerUserId, string TeamIdsKey),
        TimedCacheEntry<IReadOnlyList<CrmPipelineAccess>>
    > _pipelineAccessCache = new();

    private async Task<CrmTenantSettings?> LoadTenantSettingsAsync(
        Guid tenantId,
        CancellationToken ct
    )
    {
        if (_tenantSettingsCache.TryGetValue(tenantId, out var cached))
            return cached;

        var settings = await _dbContext
            .TenantSettings.Where(s => s.TenantId == tenantId && !s.IsDeleted)
            .AsNoTracking()
            .FirstOrDefaultAsync(ct);

        _tenantSettingsCache[tenantId] = settings;
        return settings;
    }

    private async Task<HashSet<Guid>> GetRestrictedPipelineIdsAsync(
        Guid tenantId,
        CancellationToken ct
    )
    {
        if (_restrictedPipelineIdsCache.TryGetValue(tenantId, out var cached))
            return cached;

        var ids = await _dbContext
            .Pipelines.AsNoTracking()
            .Where(p =>
                p.TenantId == tenantId
                && !p.IsDeleted
                && p.AccessMode == CrmPipelineAccessMode.Restricted
            )
            .Select(p => p.Id)
            .ToListAsync(ct);

        var set = new HashSet<Guid>(ids);
        _restrictedPipelineIdsCache[tenantId] = set;
        return set;
    }

    private async Task<IReadOnlyList<CrmRecordManagerGrant>> GetActiveManagerGrantsAsync(
        Guid tenantId,
        Guid callerUserId,
        DateTime utcNow,
        CancellationToken ct
    )
    {
        var key = (tenantId, callerUserId);
        if (_managerGrantsCache.TryGetValue(key, out var cached) && cached.FloorUtc <= utcNow)
            return cached
                .Value.Where(g => g.ExpiresAtUtc == null || g.ExpiresAtUtc > utcNow)
                .ToList();

        var rows = await _dbContext
            .RecordManagerGrants.Where(g =>
                g.TenantId == tenantId
                && !g.IsDeleted
                && g.ManagerUserId == callerUserId
                && g.RevokedAtUtc == null
                && (g.ExpiresAtUtc == null || g.ExpiresAtUtc > utcNow)
            )
            .AsNoTracking()
            .ToListAsync(ct);

        _managerGrantsCache[key] = new TimedCacheEntry<IReadOnlyList<CrmRecordManagerGrant>>(
            rows,
            utcNow
        );
        return rows;
    }

    private async Task<IReadOnlyList<CrmPipelineAccess>> GetPipelineAccessEntriesAsync(
        Guid tenantId,
        Guid callerUserId,
        DateTime utcNow,
        IReadOnlySet<Guid> teamIdsForAcl,
        CancellationToken ct
    )
    {
        var sortedTeams =
            teamIdsForAcl.Count == 0
                ? Array.Empty<Guid>()
                : teamIdsForAcl.OrderBy(id => id).ToArray();
        var teamsKey = sortedTeams.Length == 0 ? string.Empty : string.Join(',', sortedTeams);
        var key = (tenantId, callerUserId, teamsKey);

        if (_pipelineAccessCache.TryGetValue(key, out var cached) && cached.FloorUtc <= utcNow)
            return cached
                .Value.Where(a => a.ExpiresAtUtc == null || a.ExpiresAtUtc > utcNow)
                .ToList();

        var rows = new List<CrmPipelineAccess>();
        if (sortedTeams.Length <= 500)
        {
            rows = await _dbContext
                .PipelineAccessEntries.Where(a =>
                    a.TenantId == tenantId
                    && !a.IsDeleted
                    && a.RevokedAtUtc == null
                    && (a.ExpiresAtUtc == null || a.ExpiresAtUtc > utcNow)
                    && a.AccessLevel >= CrmPipelineAccessLevel.Viewer
                    && (
                        (a.PrincipalKind == "User" && a.PrincipalId == callerUserId)
                        || (a.PrincipalKind == "Team" && sortedTeams.Contains(a.PrincipalId))
                    )
                )
                .AsNoTracking()
                .ToListAsync(ct);
        }
        else
        {
            var userRows = await _dbContext
                .PipelineAccessEntries.Where(a =>
                    a.TenantId == tenantId
                    && !a.IsDeleted
                    && a.RevokedAtUtc == null
                    && (a.ExpiresAtUtc == null || a.ExpiresAtUtc > utcNow)
                    && a.AccessLevel >= CrmPipelineAccessLevel.Viewer
                    && a.PrincipalKind == "User"
                    && a.PrincipalId == callerUserId
                )
                .AsNoTracking()
                .ToListAsync(ct);
            rows.AddRange(userRows);

            foreach (var teamBatch in sortedTeams.Chunk(500))
            {
                var teamRows = await _dbContext
                    .PipelineAccessEntries.Where(a =>
                        a.TenantId == tenantId
                        && !a.IsDeleted
                        && a.RevokedAtUtc == null
                        && (a.ExpiresAtUtc == null || a.ExpiresAtUtc > utcNow)
                        && a.AccessLevel >= CrmPipelineAccessLevel.Viewer
                        && a.PrincipalKind == "Team"
                        && teamBatch.Contains(a.PrincipalId)
                    )
                    .AsNoTracking()
                    .ToListAsync(ct);
                rows.AddRange(teamRows);
            }
        }

        _pipelineAccessCache[key] = new TimedCacheEntry<IReadOnlyList<CrmPipelineAccess>>(
            rows,
            utcNow
        );
        return rows;
    }

    private void OnDbContextSavedChanges(object? sender, SavedChangesEventArgs e)
    {
        _tenantSettingsCache.Clear();
        _restrictedPipelineIdsCache.Clear();
        _managerGrantsCache.Clear();
        _pipelineAccessCache.Clear();
    }

    public void Dispose()
    {
        if (_dbContext is not null)
        {
            _dbContext.SavedChanges -= OnDbContextSavedChanges;
        }
    }
}
