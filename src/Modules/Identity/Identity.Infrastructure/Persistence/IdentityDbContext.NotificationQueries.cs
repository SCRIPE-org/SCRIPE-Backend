using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence;

/// <summary>
/// Notification recipient resolution queries for <see cref="IdentityDbContext"/>.
/// </summary>
public abstract partial class IdentityDbContext
{
    /// <inheritdoc />
    public async Task<List<Guid>> GetUserIdsByRoleAsync(
        Guid roleId,
        Guid? tenantId,
        CancellationToken ct = default
    )
    {
        return await (
            from assignment in AdminRoles.IgnoreQueryFilters().AsNoTracking()
            join admin in Admins.IgnoreQueryFilters().AsNoTracking()
                on assignment.AdminId equals admin.Id
            join role in Roles.IgnoreQueryFilters().AsNoTracking()
                on assignment.RoleId equals role.Id
            where
                assignment.RoleId == roleId
                && !assignment.IsDeleted
                && !admin.IsDeleted
                && admin.TenantId == tenantId
                && !role.IsDeleted
                && (role.TenantId == null || role.TenantId == tenantId)
                && (assignment.TenantId == null || assignment.TenantId == tenantId)
            select admin.Id
        )
            .Distinct()
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public Task<bool> IsRecipientInTenantScopeAsync(
        Guid recipientId,
        Guid? tenantId,
        CancellationToken ct = default
    ) =>
        Admins
            .IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(
                admin => admin.Id == recipientId && !admin.IsDeleted && admin.TenantId == tenantId,
                ct
            );

    /// <inheritdoc />
    public async Task<List<Guid>> GetUserIdsByTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await Admins
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => a.TenantId == tenantId && !a.IsDeleted)
            .Select(a => a.Id)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<List<Guid>> GetAllUserIdsAsync(CancellationToken ct = default)
    {
        return await Admins
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => !a.IsDeleted)
            .Select(a => a.Id)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<string?> GetRecipientEmailAsync(
        Guid recipientId,
        CancellationToken ct = default
    )
    {
        // The dispatch contract carries an untyped ID. A missing address or a deleted
        // principal must never redirect a message to the other account family.
        var addresses = await Admins
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => a.Id == recipientId)
            .Select(a => a.IsDeleted ? null : a.Email)
            .Concat(
                CustomerAccounts
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(c => c.Id == recipientId)
                    .Select(c => c.IsDeleted ? null : c.Email)
            )
            .Take(2)
            .ToListAsync(ct);

        return addresses.Count == 1 && !string.IsNullOrWhiteSpace(addresses[0])
            ? addresses[0]
            : null;
    }
}
