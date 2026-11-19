using Core.Application.Abstractions;
using Core.Application.DataExchange;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.DataExchange;

/// <summary>
/// Caller priority and effective permission boundary resolution for <see cref="AdminDataExchangeProvider"/>.
/// </summary>
public sealed partial class AdminDataExchangeProvider
{
    private async Task<(
        int AssignerBestPriority,
        HashSet<string> CurrentPermissions
    )> ResolveCallerPrivilegeBoundsAsync(
        ICurrentUser actorProxy,
        Guid actorId,
        DataExchangeExecutionContext context
    )
    {
        var assignerBestPriority = int.MaxValue;
        var currentPermissions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var now = DateTime.UtcNow;
        var ambient = DataExchangeAmbientContext.Current;
        var isMembershipContext =
            actorProxy.IsMembershipContext
            || (
                ambient is { UserId: var ambUserId }
                && ambUserId == actorId
                && ambient.IsMembershipContext
            );

        if (isMembershipContext)
        {
            var membership = await db
                .TenantMemberships.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(m =>
                    !m.IsDeleted
                    && m.IsActive
                    && m.AdminId == actorId
                    && m.MemberTenantId == context.TenantId
                    && (!m.ExpiresAt.HasValue || m.ExpiresAt > now)
                )
                .Select(m => new { m.EffectiveRoleCode })
                .FirstOrDefaultAsync(context.CancellationToken);

            if (membership is not null)
            {
                if (!string.IsNullOrWhiteSpace(membership.EffectiveRoleCode))
                {
                    var effectiveCode = membership.EffectiveRoleCode.Trim();
                    if (!IsExcludedPlatformRoleCode(effectiveCode))
                    {
                        var effectiveRole = await db
                            .Roles.IgnoreQueryFilters()
                            .AsNoTracking()
                            .Include(r => r.RolePermissions)
                                .ThenInclude(rp => rp.Permission)
                            .Where(r =>
                                !r.IsDeleted
                                && r.IsActive
                                && r.Code == effectiveCode
                                && (
                                    r.TenantId == context.TenantId
                                    || (r.TenantId == null && r.IsSystem)
                                )
                            )
                            .OrderBy(r => r.TenantId == context.TenantId ? 0 : 1)
                            .FirstOrDefaultAsync(context.CancellationToken);

                        if (effectiveRole is not null)
                        {
                            assignerBestPriority = effectiveRole.Priority;
                            currentPermissions = effectiveRole
                                .RolePermissions.Where(rp =>
                                    !rp.IsDeleted
                                    && rp.Permission is not null
                                    && !rp.Permission.IsDeleted
                                    && rp.Permission.IsActive
                                    && !rp.Permission.PlatformOnly
                                )
                                .Select(rp => rp.Permission.PermissionCode)
                                .ToHashSet(StringComparer.OrdinalIgnoreCase);
                        }
                    }
                }
                else
                {
                    var scopedRoleCodes = actorProxy
                        .Roles.Where(code =>
                            !string.IsNullOrWhiteSpace(code)
                            && !IsExcludedPlatformRoleCode(code.Trim())
                        )
                        .Select(code => code.Trim())
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();

                    if (scopedRoleCodes.Count > 0)
                    {
                        var scopedRoles = await db
                            .Roles.IgnoreQueryFilters()
                            .AsNoTracking()
                            .Include(r => r.RolePermissions)
                                .ThenInclude(rp => rp.Permission)
                            .Where(r =>
                                !r.IsDeleted
                                && r.IsActive
                                && scopedRoleCodes.Contains(r.Code)
                                && (
                                    r.TenantId == context.TenantId
                                    || (r.TenantId == null && r.IsSystem)
                                )
                            )
                            .ToListAsync(context.CancellationToken);

                        if (scopedRoles.Count > 0)
                        {
                            assignerBestPriority = scopedRoles.Min(r => r.Priority);
                            currentPermissions = scopedRoles
                                .SelectMany(r =>
                                    r.RolePermissions.Where(rp =>
                                            !rp.IsDeleted
                                            && rp.Permission is not null
                                            && !rp.Permission.IsDeleted
                                            && rp.Permission.IsActive
                                            && !rp.Permission.PlatformOnly
                                        )
                                        .Select(rp => rp.Permission.PermissionCode)
                                )
                                .ToHashSet(StringComparer.OrdinalIgnoreCase);
                        }
                    }
                }
            }
        }
        else
        {
            var callerAdmin = await adminRepository.GetWithRolesAsync(
                actorId,
                context.CancellationToken
            );
            callerAdmin ??= await db
                .Admins.IgnoreQueryFilters()
                .AsNoTracking()
                .Include(a => a.AdminRoles)
                    .ThenInclude(ar => ar.Role)
                        .ThenInclude(r => r.RolePermissions)
                            .ThenInclude(rp => rp.Permission)
                .FirstOrDefaultAsync(
                    a => !a.IsDeleted && a.Id == actorId,
                    context.CancellationToken
                );

            var activeAssignments =
                callerAdmin
                    ?.AdminRoles.Where(ar =>
                        ar.IsActive
                        && !ar.IsDeleted
                        && ar.Role is not null
                        && !ar.Role.IsDeleted
                        && ar.Role.IsActive
                        && (!ar.ExpiresAt.HasValue || ar.ExpiresAt > now)
                        && (
                            !ar.TenantId.HasValue
                            || ar.TenantId == context.TenantId
                            || ar.InheritToChildren
                        )
                    )
                    .ToList()
                ?? [];

            assignerBestPriority = activeAssignments
                .Select(ar => ar.Role.Priority)
                .DefaultIfEmpty(int.MaxValue)
                .Min();

            currentPermissions = activeAssignments
                .SelectMany(ar =>
                    ar.Role.RolePermissions.Where(rp =>
                            !rp.IsDeleted && rp.Permission is not null && !rp.Permission.IsDeleted
                        )
                        .Select(rp => rp.Permission.PermissionCode)
                )
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        var actorPermissions = actorProxy
            .Permissions.Where(p => !string.IsNullOrWhiteSpace(p))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (actorPermissions.Count > 0)
            currentPermissions.IntersectWith(actorPermissions);
        else if (
            isMembershipContext
            && ambient is { UserId: var uid, EffectivePermissions: { } effectivePerms }
            && uid == actorId
            && effectivePerms.Count == 0
        )
            currentPermissions.Clear();

        return (assignerBestPriority, currentPermissions);
    }
}
