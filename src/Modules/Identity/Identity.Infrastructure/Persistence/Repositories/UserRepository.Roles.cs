using Core.Domain.RowLevelSecurity;
using Core.Domain.Specifications;
using Core.Infrastructure.RowLevelSecurity;
using Identity.Domain.Entities;
using Identity.Domain.Models;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Direct role assignment, transfer, and expiring-role queries for <see cref="AdminRepository"/>.
/// </summary>
public partial class UserRepository
{
    /// <summary>
    /// Transfers administrator role assignments from a source role to a target role within matching tenants.
    /// </summary>
    public async Task<int> TransferAdminsFromRoleToRoleAsync(
        Guid fromRoleId,
        Guid toRoleId,
        CancellationToken ct = default
    )
    {
        var context = (IdentityDbContext)Context;

        var adminRoles = await context
            .AdminRoles.Where(new AdminRoleByRoleSpec(fromRoleId))
            .ToListAsync(ct);

        if (adminRoles.Count == 0)
            return 0;

        var transferred = 0;
        foreach (var adminRole in adminRoles)
        {
            var hasExisting = await context.AdminRoles.AnyAsync(
                ar =>
                    ar.AdminId == adminRole.AdminId
                    && ar.RoleId == toRoleId
                    && ar.TenantId == adminRole.TenantId,
                ct
            );

            if (!hasExisting)
            {
                context.AdminRoles.Add(
                    new UserRole
                    {
                        Id = Guid.NewGuid(),
                        AdminId = adminRole.AdminId,
                        RoleId = toRoleId,
                        TenantId = adminRole.TenantId,
                    }
                );
                transferred++;
            }

            context.AdminRoles.Remove(adminRole);
        }

        await context.SaveChangesAsync(ct);
        return transferred;
    }

    /// <summary>
    /// Hard-deletes all role assignments for an administrator bypassing change tracking and tenant filters.
    /// </summary>
    public async Task<int> RemoveAllRolesAsync(Guid adminId, CancellationToken ct = default)
    {
        using var _ = BeginCrossTenantTransfer(nameof(RemoveAllRolesAsync));
        var context = (IdentityDbContext)Context;

        return await context
            .AdminRoles.IgnoreQueryFilters()
            .Where(new AdminRoleByAdminSpec(adminId))
            .ExecuteDeleteAsync(ct);
    }

    /// <summary>
    /// Hard-deletes all user-group memberships for an administrator bypassing change tracking and tenant filters.
    /// </summary>
    public async Task<int> RemoveAllUserGroupsAsync(Guid adminId, CancellationToken ct = default)
    {
        using var _ = BeginCrossTenantTransfer(nameof(RemoveAllUserGroupsAsync));
        var context = (IdentityDbContext)Context;

        return await context
            .AdminUserGroups.IgnoreQueryFilters()
            .Where(aug => aug.AdminId == adminId)
            .ExecuteDeleteAsync(ct);
    }

    /// <summary>
    /// Updates an administrator's tenant placement, super-admin flag, and username directly in the database.
    /// </summary>
    public async Task<int> UpdateDirectAsync(
        Guid adminId,
        Guid? newTenantId,
        bool isSuperAdmin,
        string newUsername,
        CancellationToken ct = default
    )
    {
        using var _ = BeginCrossTenantTransfer(nameof(UpdateDirectAsync));
        return await AsQueryable()
            .IgnoreQueryFilters()
            .Where(new ByIdSpec<global::Identity.Domain.Entities.User>(adminId))
            .ExecuteUpdateAsync(
                s =>
                    s.SetProperty(a => a.TenantId, newTenantId)
                        .SetProperty(a => a.IsSuperAdmin, isSuperAdmin)
                        .SetProperty(a => a.Username, newUsername)
                        .SetProperty(a => a.ModifiedAt, DateTime.UtcNow),
                ct
            );
    }

    /// <inheritdoc />
    public void AddAdminRole(UserRole adminRole)
    {
        var context = (IdentityDbContext)Context;
        context.AdminRoles.Add(adminRole);
    }

    /// <summary>
    /// Directly inserts a single active role assignment for an administrator without loading the admin entity.
    /// </summary>
    public async Task AddRoleDirectAsync(
        Guid adminId,
        Guid roleId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        using var _ = BeginCrossTenantTransfer(nameof(AddRoleDirectAsync));
        var context = (IdentityDbContext)Context;

        var adminRole = new UserRole
        {
            Id = Guid.NewGuid(),
            AdminId = adminId,
            RoleId = roleId,
            TenantId = tenantId,
            CreatedAt = DateTime.UtcNow,
            IsActive = true,
            InheritToChildren = true,
        };

        context.AdminRoles.Add(adminRole);
        await context.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Bulk-inserts role assignments directly into the database context.
    /// </summary>
    public async Task AddRolesDirectAsync(
        IEnumerable<UserRole> roles,
        CancellationToken ct = default
    )
    {
        var context = (IdentityDbContext)Context;
        await context.AdminRoles.AddRangeAsync(roles, ct);
        await context.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Hard-deletes administrator role assignments belonging strictly to the specified tenant scope (or global when null).
    /// </summary>
    public async Task<int> RemoveRolesByScopeAsync(
        Guid adminId,
        Guid? scopeTenantId,
        CancellationToken ct = default
    )
    {
        var context = (IdentityDbContext)Context;

        var query = context
            .AdminRoles.IgnoreQueryFilters()
            .Where(new AdminRoleByAdminSpec(adminId));

        query = scopeTenantId.HasValue
            ? query.Where(ar => ar.TenantId == scopeTenantId.Value)
            : query.Where(ar => ar.TenantId == null);

        return await query.ExecuteDeleteAsync(ct);
    }

    /// <summary>
    /// Retrieves active role identifiers assigned to an administrator without loading entity graphs.
    /// </summary>
    public async Task<List<Guid>> GetRoleIdsForAdminAsync(
        Guid adminId,
        CancellationToken ct = default
    )
    {
        var context = (IdentityDbContext)Context;
        return await context
            .AdminRoles.AsNoTracking()
            .Where(ar => ar.AdminId == adminId && !ar.IsDeleted)
            .Select(ar => ar.RoleId)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Retrieves projected active administrator role assignments expiring within the specified UTC day window.
    /// </summary>
    public async Task<IReadOnlyList<ExpiringAdminRoleProjection>> GetExpiringRoleAssignmentsAsync(
        IReadOnlyList<Guid>? accessibleTenantIds,
        int withinDays,
        CancellationToken ct = default
    )
    {
        if (accessibleTenantIds is { Count: 0 })
            return Array.Empty<ExpiringAdminRoleProjection>();

        var context = (IdentityDbContext)Context;
        var now = DateTime.UtcNow;
        var cutoff = now.AddDays(Math.Max(0, withinDays));

        var query = context
            .AdminRoles.AsNoTracking()
            .Where(ar =>
                ar.IsActive
                && !ar.IsDeleted
                && ar.ExpiresAt.HasValue
                && ar.ExpiresAt.Value >= now
                && ar.ExpiresAt.Value <= cutoff
                && ar.Admin.IsActive
                && !ar.Admin.IsDeleted
                && ar.Role.IsActive
                && !ar.Role.IsDeleted
            );

        if (accessibleTenantIds != null)
        {
            query = query.Where(ar =>
                ar.TenantId.HasValue && accessibleTenantIds.Contains(ar.TenantId.Value)
            );
        }

        return await query
            .OrderBy(ar => ar.ExpiresAt)
            .ThenBy(ar => ar.Admin.Username)
            .Select(ar => new ExpiringAdminRoleProjection(
                ar.Admin.Username,
                ar.Role.NameEn,
                ar.ExpiresAt!.Value,
                ar.Tenant != null ? ar.Tenant.Name : null
            ))
            .ToListAsync(ct);
    }

    private static IDisposable BeginCrossTenantTransfer(string operation) =>
        RlsElevationScope.BeginAmbient(
            RlsElevationReason.PlatformCrossTenant,
            $"AdminRepository.{operation}"
        );
}
