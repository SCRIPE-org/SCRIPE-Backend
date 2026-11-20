using Core.Application.Abstractions;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Resolves scoped roles and target-tenant-entitled permissions for an administrator
/// operating under a standing <c>TenantMembership</c> via <c>X-Tenant-Context</c>
/// without mutating the caller's cached home-tenant permissions.
/// </summary>
public sealed class TenantMembershipContextResolver : ITenantMembershipContextResolver
{
    private static readonly HashSet<string> ExcludedPlatformSuperAdminCodes = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "SUPER_ADMIN",
        "SYSTEM_SUPER_ADMIN",
        "PLATFORM_SUPER_ADMIN",
    };

    private readonly IdentityDbContext _db;

    /// <summary>
    /// Initializes a new instance of <see cref="TenantMembershipContextResolver"/>.
    /// </summary>
    public TenantMembershipContextResolver(IdentityDbContext db)
    {
        _db = db;
    }

    /// <inheritdoc />
    public async Task<TenantMembershipSecurityContext?> ResolveAsync(
        Guid adminId,
        Guid targetTenantId,
        CancellationToken ct = default
    )
    {
        var now = DateTime.UtcNow;

        var membership = await _db
            .TenantMemberships.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(m =>
                !m.IsDeleted
                && m.AdminId == adminId
                && m.MemberTenantId == targetTenantId
                && (m.ExpiresAt == null || m.ExpiresAt > now)
                && !m.MemberTenant.IsDeleted
                && m.MemberTenant.IsActive
                && !m.MemberTenant.IsSuspended
                && !m.Admin.IsDeleted
                && m.Admin.IsActive
            )
            .Select(m => new { m.EffectiveRoleCode })
            .FirstOrDefaultAsync(ct);

        if (membership is null)
        {
            return null;
        }

        var targetEntitledRows = await _db
            .TenantPermissions.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(tp =>
                tp.TenantId == targetTenantId
                && !tp.IsDeleted
                && tp.IsActive
                && !tp.Permission.IsDeleted
                && tp.Permission.IsActive
                && !tp.Permission.PlatformOnly
            )
            .Select(tp => new
            {
                tp.PermissionId,
                Code = tp.Permission.Resource + "." + tp.Permission.Action,
            })
            .ToListAsync(ct);

        var allowedByPermissionId = new Dictionary<Guid, string>(targetEntitledRows.Count);
        foreach (var row in targetEntitledRows)
        {
            allowedByPermissionId[row.PermissionId] = row.Code;
        }

        if (!string.IsNullOrWhiteSpace(membership.EffectiveRoleCode))
        {
            return await ResolveExplicitRoleAsync(
                membership.EffectiveRoleCode.Trim(),
                targetTenantId,
                allowedByPermissionId,
                ct
            );
        }

        return await ResolveInheritedRolesAsync(adminId, now, allowedByPermissionId, ct);
    }

    private async Task<TenantMembershipSecurityContext> ResolveExplicitRoleAsync(
        string effectiveRoleCode,
        Guid targetTenantId,
        IReadOnlyDictionary<Guid, string> allowedByPermissionId,
        CancellationToken ct
    )
    {
        if (ExcludedPlatformSuperAdminCodes.Contains(effectiveRoleCode))
        {
            return new TenantMembershipSecurityContext(
                Array.Empty<string>(),
                new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            );
        }

        var role = await _db
            .Roles.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(r =>
                !r.IsDeleted
                && r.IsActive
                && r.Code == effectiveRoleCode
                && (r.TenantId == targetTenantId || (r.TenantId == null && r.IsSystem))
            )
            .OrderBy(r => r.TenantId == targetTenantId ? 0 : 1)
            .Select(r => new
            {
                r.Code,
                PermissionIds = r
                    .RolePermissions.Where(rp =>
                        !rp.IsDeleted
                        && !rp.Permission.IsDeleted
                        && rp.Permission.IsActive
                        && !rp.Permission.PlatformOnly
                    )
                    .Select(rp => rp.PermissionId)
                    .ToList(),
            })
            .FirstOrDefaultAsync(ct);

        if (role is null)
        {
            return new TenantMembershipSecurityContext(
                Array.Empty<string>(),
                new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            );
        }

        var permissions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var permId in role.PermissionIds)
        {
            if (allowedByPermissionId.TryGetValue(permId, out var code))
            {
                permissions.Add(code);
            }
        }

        return new TenantMembershipSecurityContext([role.Code], permissions);
    }

    private async Task<TenantMembershipSecurityContext> ResolveInheritedRolesAsync(
        Guid adminId,
        DateTime now,
        IReadOnlyDictionary<Guid, string> allowedByPermissionId,
        CancellationToken ct
    )
    {
        var directRoles = await _db
            .AdminRoles.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(ar =>
                ar.AdminId == adminId
                && ar.IsActive
                && !ar.IsDeleted
                && (ar.ExpiresAt == null || ar.ExpiresAt > now)
                && !ar.Role.IsDeleted
                && ar.Role.IsActive
            )
            .Select(ar => new
            {
                ar.Role.Code,
                PermissionIds = ar
                    .Role.RolePermissions.Where(rp =>
                        !rp.IsDeleted
                        && !rp.Permission.IsDeleted
                        && rp.Permission.IsActive
                        && !rp.Permission.PlatformOnly
                    )
                    .Select(rp => rp.PermissionId)
                    .ToList(),
            })
            .ToListAsync(ct);

        var groupRoles = await _db
            .AdminUserGroups.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(aug =>
                aug.AdminId == adminId
                && !aug.IsDeleted
                && aug.UserGroup.IsActive
                && !aug.UserGroup.IsDeleted
            )
            .SelectMany(aug =>
                aug.UserGroup.UserGroupRoles.Where(ugr =>
                    !ugr.IsDeleted && !ugr.Role.IsDeleted && ugr.Role.IsActive
                )
            )
            .Select(ugr => new
            {
                ugr.Role.Code,
                PermissionIds = ugr
                    .Role.RolePermissions.Where(rp =>
                        !rp.IsDeleted
                        && !rp.Permission.IsDeleted
                        && rp.Permission.IsActive
                        && !rp.Permission.PlatformOnly
                    )
                    .Select(rp => rp.PermissionId)
                    .ToList(),
            })
            .ToListAsync(ct);

        var roleCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var permissions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var role in directRoles.Concat(groupRoles))
        {
            if (ExcludedPlatformSuperAdminCodes.Contains(role.Code))
            {
                continue;
            }

            roleCodes.Add(role.Code);
            foreach (var permId in role.PermissionIds)
            {
                if (allowedByPermissionId.TryGetValue(permId, out var code))
                {
                    permissions.Add(code);
                }
            }
        }

        return new TenantMembershipSecurityContext(roleCodes.ToList(), permissions);
    }
}
