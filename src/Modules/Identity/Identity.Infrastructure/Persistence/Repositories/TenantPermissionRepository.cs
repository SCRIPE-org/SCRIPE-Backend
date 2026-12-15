using Core.Domain.Entities;
using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Domain.Specifications;
using Identity.Infrastructure.Persistence.Seeding;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Tenant Permission Repository component within the identity, billing, or system layers.
/// </summary>
public class TenantPermissionRepository : ITenantPermissionRepository
{
    private readonly IdentityDbContext _context;

    /// <summary>
    /// Initializes a new instance of <see cref="TenantPermissionRepository"/>.
    /// </summary>
    public TenantPermissionRepository(IdentityDbContext context)
    {
        _context = context;
    }

    /// <inheritdoc />
    public async Task<List<TenantPermission>> GetByTenantIdAsync(
        Guid tenantId,
        CancellationToken ct
    )
    {
        // Must bypass tenant isolation filter — called from TenantPermissionManager
        // during system-level operations (e.g. admin creating a new tenant where
        // CurrentTenantId is null but we need to query the new tenant's permissions).
        return await _context
            .TenantPermissions.IgnoreQueryFilters()
            .AsNoTracking()
            .Include(tp => tp.Permission)
            .Where(tp => !tp.IsDeleted && tp.IsActive)
            .Where(new TenantPermissionByTenantSpec(tenantId))
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<List<Guid>> GetPermissionIdsForTenantAsync(
        Guid tenantId,
        CancellationToken ct
    )
    {
        // Must bypass tenant isolation filter — called from TenantPermissionManager
        // during system-level subscription sync operations.
        return await _context
            .TenantPermissions.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(tp => !tp.IsDeleted && tp.IsActive)
            .Where(new TenantPermissionByTenantSpec(tenantId))
            .Select(tp => tp.PermissionId)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Get ALL tenant permissions INCLUDING soft-deleted ones.
    /// Required for resurrection logic to avoid unique constraint violations.
    /// </summary>
    public async Task<List<TenantPermission>> GetAllIncludingDeletedAsync(
        Guid tenantId,
        CancellationToken ct
    )
    {
        return await _context
            .TenantPermissions.IgnoreQueryFilters()
            .Where(new TenantPermissionByTenantSpec(tenantId))
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task AddRangeAsync(
        IEnumerable<TenantPermission> tenantPermissions,
        CancellationToken ct
    )
    {
        await _context.TenantPermissions.AddRangeAsync(tenantPermissions, ct);
    }

    /// <inheritdoc />
    public async Task AddAsync(TenantPermission tenantPermission, CancellationToken ct)
    {
        await _context.TenantPermissions.AddAsync(tenantPermission, ct);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(Guid tenantId, Guid permissionId, CancellationToken ct)
    {
        var entity = await _context.TenantPermissions.FirstOrDefaultAsync(
            tp => tp.TenantId == tenantId && tp.PermissionId == permissionId,
            ct
        );
        if (entity != null)
        {
            _context.TenantPermissions.Remove(entity);
        }
    }

    /// <inheritdoc />
    public async Task<bool> TenantHasPermissionAsync(
        Guid tenantId,
        Guid permissionId,
        CancellationToken ct
    )
    {
        // Must bypass tenant isolation filter — may be called from system-level operations.
        return await _context
            .TenantPermissions.IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(
                tp => tp.TenantId == tenantId && tp.PermissionId == permissionId && !tp.IsDeleted,
                ct
            );
    }

    /// <summary>
    /// Hard delete ALL permissions for a tenant (ignoring soft-delete filters).
    /// Uses ExecuteDeleteAsync to bypass the AuditableEntityInterceptor
    /// which would otherwise convert this to a soft-delete.
    /// </summary>
    public async Task<int> RemoveAllDirectAsync(Guid tenantId, CancellationToken ct)
    {
        var hadSecurityPolicyUpdate = await _context
            .TenantPermissions.IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(
                tp =>
                    !tp.IsDeleted
                    && tp.TenantId == tenantId
                    && _context.Permissions.Any(p =>
                        p.Id == tp.PermissionId
                        && p.Resource == "tenant_security_policy"
                        && p.Action == "update"
                    ),
                ct
            );

        if (hadSecurityPolicyUpdate)
        {
            await MarkSecurityPolicyRolloutStateCoreAsync(new[] { tenantId }, ct);
        }

        return await _context
            .TenantPermissions.IgnoreQueryFilters()
            .Where(new TenantPermissionByTenantSpec(tenantId))
            .ExecuteDeleteAsync(ct);
    }

    /// <inheritdoc />
    public async Task<int> HardDeletePermissionsFromTenantsAsync(
        IEnumerable<Guid> tenantIds,
        IEnumerable<Guid> permissionIds,
        CancellationToken ct
    )
    {
        var tenantIdList = tenantIds.ToList();
        var permIdList = permissionIds.ToList();
        if (tenantIdList.Count == 0 || permIdList.Count == 0)
            return 0;

        var securityPolicyPermIds = await _context
            .Permissions.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(p =>
                permIdList.Contains(p.Id)
                && p.Resource == "tenant_security_policy"
                && p.Action == "update"
            )
            .Select(p => p.Id)
            .ToListAsync(ct);

        if (securityPolicyPermIds.Count > 0)
        {
            var affectedTenantIds = await _context
                .TenantPermissions.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(tp =>
                    !tp.IsDeleted
                    && tenantIdList.Contains(tp.TenantId)
                    && securityPolicyPermIds.Contains(tp.PermissionId)
                )
                .Select(tp => tp.TenantId)
                .Distinct()
                .ToListAsync(ct);

            if (affectedTenantIds.Count > 0)
            {
                await MarkSecurityPolicyRolloutStateCoreAsync(affectedTenantIds, ct);
            }
        }

        return await _context
            .TenantPermissions.IgnoreQueryFilters()
            .Where(tp => tenantIdList.Contains(tp.TenantId) && permIdList.Contains(tp.PermissionId))
            .ExecuteDeleteAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> FilterTenantIdsHavingAnyPermissionsAsync(
        IEnumerable<Guid> tenantIds,
        IEnumerable<Guid> permissionIds,
        CancellationToken ct
    )
    {
        var tenantIdList = tenantIds.ToList();
        var permIdList = permissionIds.ToList();
        if (tenantIdList.Count == 0 || permIdList.Count == 0)
            return [];

        return await _context
            .TenantPermissions.IgnoreQueryFilters()
            .Where(tp =>
                !tp.IsDeleted
                && tenantIdList.Contains(tp.TenantId)
                && permIdList.Contains(tp.PermissionId)
            )
            .Select(tp => tp.TenantId)
            .Distinct()
            .ToListAsync(ct);
    }

    private async Task MarkSecurityPolicyRolloutStateCoreAsync(
        IEnumerable<Guid> tenantIds,
        CancellationToken ct
    )
    {
        var distinctTenantIds = tenantIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinctTenantIds.Count == 0)
        {
            return;
        }

        var existingMarkers = (
            await _context
                .AuditLogs.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(a =>
                    a.EventType == RoleAndAdminSeeder.SecurityPolicyRolloutEventType
                    && a.TenantId.HasValue
                    && distinctTenantIds.Contains(a.TenantId.Value)
                )
                .Select(a => a.TenantId!.Value)
                .ToListAsync(ct)
        ).ToHashSet();

        foreach (var entry in _context.ChangeTracker.Entries<AuditLog>())
        {
            if (
                entry.Entity.EventType == RoleAndAdminSeeder.SecurityPolicyRolloutEventType
                && entry.Entity.TenantId is Guid trackedTenantId
            )
            {
                existingMarkers.Add(trackedTenantId);
            }
        }

        var now = DateTime.UtcNow;
        foreach (var tid in distinctTenantIds)
        {
            if (!existingMarkers.Add(tid))
            {
                continue;
            }

            await _context.AuditLogs.AddAsync(
                new AuditLog
                {
                    Id = Guid.NewGuid(),
                    EventType = RoleAndAdminSeeder.SecurityPolicyRolloutEventType,
                    EntityType = nameof(TenantPermission),
                    EntityId = tid.ToString("N"),
                    TenantId = tid,
                    IsSuccess = true,
                    ModuleTag = "Identity",
                    Timestamp = now,
                    Metadata = "Commercial tenant_security_policy.update rollout reconciled.",
                },
                ct
            );
        }
    }
}
