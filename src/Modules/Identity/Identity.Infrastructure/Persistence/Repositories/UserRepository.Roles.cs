using Core.Domain.RowLevelSecurity;
using Core.Domain.Specifications;
using Core.Infrastructure.RowLevelSecurity;
using Identity.Domain.Entities;
using Identity.Domain.Models;
using Identity.Domain.Specifications;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Direct role assignment, transfer, and expiring-role queries for <see cref="UserRepository"/>.
/// </summary>
public partial class UserRepository
{
    /// <summary>
    /// Transfers operator role assignments from a source role to a target role within matching tenants.
    /// </summary>
    public async Task<int> TransferUsersFromRoleToRoleAsync(
        Guid fromRoleId,
        Guid toRoleId,
        CancellationToken ct = default
    )
    {
        var context = (IdentityDbContext)Context;

        var userRoles = await context
            .UserRoles.Where(new UserRoleByRoleSpec(fromRoleId))
            .ToListAsync(ct);

        if (userRoles.Count == 0)
            return 0;

        var transferred = 0;
        foreach (var userRole in userRoles)
        {
            var hasExisting = await context.UserRoles.AnyAsync(
                ar =>
                    ar.UserId == userRole.UserId
                    && ar.RoleId == toRoleId
                    && ar.TenantId == userRole.TenantId,
                ct
            );

            if (!hasExisting)
            {
                context.UserRoles.Add(
                    new UserRole
                    {
                        Id = Guid.NewGuid(),
                        UserId = userRole.UserId,
                        RoleId = toRoleId,
                        TenantId = userRole.TenantId,
                    }
                );
                transferred++;
            }

            context.UserRoles.Remove(userRole);
        }

        await context.SaveChangesAsync(ct);
        return transferred;
    }

    /// <summary>
    /// Hard-deletes all role assignments for an operator bypassing change tracking and tenant filters.
    /// </summary>
    public async Task<int> RemoveAllRolesAsync(Guid userId, CancellationToken ct = default)
    {
        using var _ = BeginCrossTenantTransfer(nameof(RemoveAllRolesAsync));
        var context = (IdentityDbContext)Context;

        return await context
            .UserRoles.IgnoreQueryFilters()
            .Where(new UserRoleByUserSpec(userId))
            .ExecuteDeleteAsync(ct);
    }

    /// <summary>
    /// Hard-deletes all user-group memberships for an operator bypassing change tracking and tenant filters.
    /// </summary>
    public async Task<int> RemoveAllUserGroupsAsync(Guid userId, CancellationToken ct = default)
    {
        using var _ = BeginCrossTenantTransfer(nameof(RemoveAllUserGroupsAsync));
        var context = (IdentityDbContext)Context;

        return await context
            .UserGroupMemberships.IgnoreQueryFilters()
            .Where(aug => aug.UserId == userId)
            .ExecuteDeleteAsync(ct);
    }

    /// <summary>
    /// Updates an operator's tenant placement, super-user flag, and username directly in the database.
    /// </summary>
    public async Task<int> UpdateDirectAsync(
        Guid userId,
        Guid? newTenantId,
        bool isSuperUser,
        string newUsername,
        CancellationToken ct = default
    )
    {
        using var _ = BeginCrossTenantTransfer(nameof(UpdateDirectAsync));
        return await AsQueryable()
            .IgnoreQueryFilters()
            .Where(new ByIdSpec<global::Identity.Domain.Entities.User>(userId))
            .ExecuteUpdateAsync(
                s =>
                    s.SetProperty(a => a.TenantId, newTenantId)
                        .SetProperty(a => a.IsSuperUser, isSuperUser)
                        .SetProperty(a => a.Username, newUsername)
                        .SetProperty(a => a.ModifiedAt, DateTime.UtcNow),
                ct
            );
    }

    /// <inheritdoc />
    public void AddUserRole(UserRole userRole)
    {
        var context = (IdentityDbContext)Context;
        context.UserRoles.Add(userRole);
    }

    /// <summary>
    /// Directly inserts a single active role assignment for an operator without loading the user entity.
    /// </summary>
    public async Task AddRoleDirectAsync(
        Guid userId,
        Guid roleId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        using var _ = BeginCrossTenantTransfer(nameof(AddRoleDirectAsync));
        var context = (IdentityDbContext)Context;

        var userRole = new UserRole
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            RoleId = roleId,
            TenantId = tenantId,
            CreatedAt = DateTime.UtcNow,
            IsActive = true,
            InheritToChildren = true,
        };

        context.UserRoles.Add(userRole);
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
        await context.UserRoles.AddRangeAsync(roles, ct);
        await context.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Hard-deletes operator role assignments belonging strictly to the specified tenant scope (or global when null).
    /// </summary>
    public async Task<int> RemoveRolesByScopeAsync(
        Guid userId,
        Guid? scopeTenantId,
        CancellationToken ct = default
    )
    {
        var context = (IdentityDbContext)Context;

        var query = context.UserRoles.IgnoreQueryFilters().Where(new UserRoleByUserSpec(userId));

        query = scopeTenantId.HasValue
            ? query.Where(ar => ar.TenantId == scopeTenantId.Value)
            : query.Where(ar => ar.TenantId == null);

        return await query.ExecuteDeleteAsync(ct);
    }

    /// <summary>
    /// Retrieves active role identifiers assigned to an operator without loading entity graphs.
    /// </summary>
    public async Task<List<Guid>> GetRoleIdsForUserAsync(
        Guid userId,
        CancellationToken ct = default
    )
    {
        var context = (IdentityDbContext)Context;
        return await context
            .UserRoles.AsNoTracking()
            .Where(ar => ar.UserId == userId && !ar.IsDeleted)
            .Select(ar => ar.RoleId)
            .ToListAsync(ct);
    }

    /// <summary>
    /// Retrieves projected active operator role assignments expiring within the specified UTC day window.
    /// </summary>
    public async Task<IReadOnlyList<ExpiringUserRoleProjection>> GetExpiringRoleAssignmentsAsync(
        IReadOnlyList<Guid>? accessibleTenantIds,
        int withinDays,
        CancellationToken ct = default
    )
    {
        if (accessibleTenantIds is { Count: 0 })
            return Array.Empty<ExpiringUserRoleProjection>();

        var context = (IdentityDbContext)Context;
        var now = DateTime.UtcNow;
        var cutoff = now.AddDays(Math.Max(0, withinDays));

        var query = context
            .UserRoles.AsNoTracking()
            .Where(ar =>
                ar.IsActive
                && !ar.IsDeleted
                && ar.ExpiresAt.HasValue
                && ar.ExpiresAt.Value >= now
                && ar.ExpiresAt.Value <= cutoff
                && ar.User.IsActive
                && !ar.User.IsDeleted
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
            .ThenBy(ar => ar.User.Username)
            .Select(ar => new ExpiringUserRoleProjection(
                ar.User.Username,
                ar.Role.NameEn,
                ar.ExpiresAt!.Value,
                ar.Tenant != null ? ar.Tenant.Name : null
            ))
            .ToListAsync(ct);
    }

    private static IDisposable BeginCrossTenantTransfer(string operation) =>
        RlsElevationScope.BeginAmbient(
            RlsElevationReason.PlatformCrossTenant,
            $"UserRepository.{operation}"
        );
}
