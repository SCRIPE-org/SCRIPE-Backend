using Core.Application.DataExchange;
using Identity.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.DataExchange;

/// <summary>
/// Chunk-level database lookup preloading for <see cref="AdminDataExchangeProvider"/>.
/// </summary>
public sealed partial class AdminDataExchangeProvider
{
    private async Task<(
        List<CollidingAdminProjection> CollidingAdmins,
        Dictionary<Guid, global::Identity.Domain.Entities.User> ById,
        Dictionary<string, global::Identity.Domain.Entities.User> ByEmail,
        Dictionary<string, global::Identity.Domain.Entities.User> ByUsername,
        Dictionary<string, Role> RolesByCode,
        Dictionary<string, UserGroup> GroupsByCode
    )> LoadImportLookupsAsync(
        IReadOnlyList<DataExchangeRowPayload> rows,
        string tenantCode,
        DataExchangeExecutionContext context
    )
    {
        var rawEmails = rows.Select(r =>
                IdentityDataExchangeHelpers.NormalizeEmail(
                    IdentityDataExchangeHelpers.GetValue(r.Values, "Email")
                )
            )
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Select(e => e!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var prefixedUsernames = rows.Select(r =>
                IdentityDataExchangeHelpers.GetValue(r.Values, "Username")
            )
            .Where(u => !string.IsNullOrWhiteSpace(u))
            .Select(u =>
                IdentityDataExchangeHelpers
                    .BuildPrefixedAdminUsername(tenantCode, u!)
                    .ToLowerInvariant()
            )
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var targetIds = rows.Select(IdentityDataExchangeHelpers.TryResolveTargetId)
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();

        // Load ALL colliding rows ignoring soft-delete and tenant filters so soft-deleted or global username
        // unique index collisions are caught per-row instead of crashing SaveChangesAsync.
        var collidingAdmins = new List<CollidingAdminProjection>();
        foreach (var emailBatch in rawEmails.Chunk(200))
        {
            var batch = await db
                .Users.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(a =>
                    a.TenantId == context.TenantId && emailBatch.Contains(a.Email.ToLower())
                )
                .Select(a => new CollidingAdminProjection(
                    a.Id,
                    a.TenantId,
                    a.IsDeleted,
                    a.Username.ToLower(),
                    a.Email.ToLower()
                ))
                .ToListAsync(context.CancellationToken);
            collidingAdmins.AddRange(batch);
        }

        foreach (var userBatch in prefixedUsernames.Chunk(200))
        {
            var batch = await db
                .Users.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(a =>
                    a.TenantId == context.TenantId && userBatch.Contains(a.Username.ToLower())
                )
                .Select(a => new CollidingAdminProjection(
                    a.Id,
                    a.TenantId,
                    a.IsDeleted,
                    a.Username.ToLower(),
                    a.Email.ToLower()
                ))
                .ToListAsync(context.CancellationToken);
            collidingAdmins.AddRange(batch);
        }

        collidingAdmins = collidingAdmins.DistinctBy(c => c.Id).ToList();

        var candidateAdminIds = collidingAdmins
            .Where(c => !c.IsDeleted)
            .Select(c => c.Id)
            .Concat(targetIds)
            .Distinct()
            .ToList();

        // Scope strictly to context.TenantId so cross-tenant / SuperAdmin IDs never create an
        // existence or protected-admin oracle, while keeping entities tracked for same-tenant updates.
        var existingAdmins = new List<global::Identity.Domain.Entities.User>();
        foreach (var idBatch in candidateAdminIds.Chunk(200))
        {
            var batch = await db
                .Users.IgnoreQueryFilters()
                .Include(a => a.UserRoles)
                .Include(a => a.UserGroupMemberships)
                .Where(a =>
                    a.TenantId == context.TenantId && !a.IsDeleted && idBatch.Contains(a.Id)
                )
                .ToListAsync(context.CancellationToken);
            existingAdmins.AddRange(batch);
        }

        var byId = existingAdmins.ToDictionary(a => a.Id);

        var byEmail = existingAdmins
            .Where(a => a.TenantId == context.TenantId && !string.IsNullOrWhiteSpace(a.Email))
            .GroupBy(a => a.Email.ToLowerInvariant())
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var byUsername = existingAdmins
            .Where(a => a.TenantId == context.TenantId && !string.IsNullOrWhiteSpace(a.Username))
            .GroupBy(a => a.Username.ToLowerInvariant())
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var requestedRoleCodes = rows.SelectMany(r =>
                IdentityDataExchangeHelpers.ParseRoleCodes(
                    IdentityDataExchangeHelpers.GetValue(r.Values, "RoleCodes")
                )
            )
            .Select(c => c.ToLowerInvariant())
            .Distinct()
            .ToList();

        var availableRoles = new List<Role>();
        foreach (var codeBatch in requestedRoleCodes.Chunk(200))
        {
            var batch = await db
                .Roles.AsNoTracking()
                .Include(r => r.RolePermissions)
                    .ThenInclude(rp => rp.Permission)
                .Where(r =>
                    !r.IsDeleted
                    && (r.TenantId == null || r.TenantId == context.TenantId)
                    && codeBatch.Contains(r.Code.ToLower())
                )
                .ToListAsync(context.CancellationToken);
            availableRoles.AddRange(batch);
        }

        var rolesByCode = availableRoles
            .GroupBy(r => r.Code.ToLowerInvariant())
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(r => r.TenantId == context.TenantId).First(),
                StringComparer.OrdinalIgnoreCase
            );

        var requestedGroupCodes = rows.SelectMany(r =>
                IdentityDataExchangeHelpers.ParseDelimitedCodes(
                    IdentityDataExchangeHelpers.GetValue(r.Values, "UserGroupCodes")
                )
            )
            .Select(c => c.ToLowerInvariant())
            .Distinct()
            .ToList();

        var availableGroups = new List<UserGroup>();
        foreach (var codeBatch in requestedGroupCodes.Chunk(200))
        {
            var batch = await db
                .UserGroups.AsNoTracking()
                .Include(ug => ug.UserGroupRoles)
                    .ThenInclude(ugr => ugr.Role)
                        .ThenInclude(r => r.RolePermissions)
                            .ThenInclude(rp => rp.Permission)
                .Where(ug =>
                    !ug.IsDeleted
                    && ug.IsActive
                    && (ug.TenantId == null || ug.TenantId == context.TenantId)
                    && codeBatch.Contains(ug.Code.ToLower())
                )
                .ToListAsync(context.CancellationToken);
            availableGroups.AddRange(batch);
        }

        var groupsByCode = availableGroups
            .GroupBy(ug => ug.Code.ToLowerInvariant())
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(ug => ug.TenantId == context.TenantId).First(),
                StringComparer.OrdinalIgnoreCase
            );

        return (collidingAdmins, byId, byEmail, byUsername, rolesByCode, groupsByCode);
    }
}
