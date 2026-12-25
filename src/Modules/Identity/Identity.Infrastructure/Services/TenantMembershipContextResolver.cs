using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Resolves scoped roles and target-tenant-entitled permissions for an administrator
/// operating under a standing <c>TenantMembership</c> via <c>X-Tenant-Context</c>
/// without mutating the caller's cached home-tenant permissions.
/// </summary>
public sealed partial class TenantMembershipContextResolver : ITenantMembershipContextResolver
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
    private readonly IFeatureChecker? _featureChecker;
    private readonly IPermissionCatalogCache? _permissionCatalog;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of <see cref="TenantMembershipContextResolver"/>.
    /// </summary>
    public TenantMembershipContextResolver(
        IdentityDbContext db,
        IFeatureChecker? featureChecker = null,
        IPermissionCatalogCache? permissionCatalog = null,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _db = db;
        _featureChecker = featureChecker;
        _permissionCatalog = permissionCatalog;
        _rlsElevation = rlsElevation;
    }

    /// <inheritdoc />
    public async Task<TenantMembershipSecurityContext?> ResolveAsync(
        Guid adminId,
        Guid targetTenantId,
        CancellationToken ct = default
    )
    {
        using var rlsScope = BeginIdentityResolution(
            "TenantMembershipContextResolver.ResolveAsync"
        );
        var now = DateTime.UtcNow;

        var membership = await _db
            .TenantMemberships.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(m =>
                !m.IsDeleted
                && m.UserId == adminId
                && m.MemberTenantId == targetTenantId
                && (m.ExpiresAt == null || m.ExpiresAt > now)
                && !m.MemberTenant.IsDeleted
                && m.MemberTenant.IsActive
                && !m.MemberTenant.IsSuspended
                && !m.User.IsDeleted
                && m.User.IsActive
            )
            .Select(m => new { m.EffectiveRoleCode, AdminHomeTenantId = m.User.TenantId })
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
                tp.Permission.Resource,
                tp.Permission.Action,
                Code = tp.Permission.Resource + "." + tp.Permission.Action,
            })
            .ToListAsync(ct);

        HashSet<string>? featureEnabledCodes = null;
        if (_featureChecker is not null && _permissionCatalog is not null)
        {
            featureEnabledCodes = await _permissionCatalog.FilterFeatureEnabledPermissionsAsync(
                targetEntitledRows.Select(r => r.Code),
                _featureChecker,
                targetTenantId,
                allowPlatformOnly: false,
                ct: ct
            );
        }

        var allowedByPermissionId = new Dictionary<Guid, string>(targetEntitledRows.Count);
        var codeToResource = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var knownResources = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in targetEntitledRows)
        {
            if (featureEnabledCodes is not null && !featureEnabledCodes.Contains(row.Code))
            {
                continue;
            }

            allowedByPermissionId[row.PermissionId] = row.Code;
            if (!string.IsNullOrWhiteSpace(row.Resource))
            {
                var r = row.Resource.Trim().ToLowerInvariant();
                knownResources.Add(r);
                codeToResource[row.Code.Trim().ToLowerInvariant()] = r;
            }
        }

        var includeHomeGroupRestrictions =
            string.IsNullOrWhiteSpace(membership.EffectiveRoleCode)
            && membership.AdminHomeTenantId.HasValue;

        var groupRestrictions = await _db
            .UserGroupMemberships.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(aug =>
                aug.UserId == adminId
                && !aug.IsDeleted
                && aug.UserGroup.IsActive
                && !aug.UserGroup.IsDeleted
                && (
                    aug.UserGroup.TenantId == null
                    || aug.UserGroup.TenantId == targetTenantId
                    || (
                        includeHomeGroupRestrictions
                        && aug.UserGroup.TenantId == membership.AdminHomeTenantId!.Value
                    )
                )
            )
            .SelectMany(aug => aug.UserGroup.UserGroupRestrictions.Where(r => !r.IsDeleted))
            .Select(r => new KeyValuePair<string, string>(r.PermissionCode, r.RestrictedFieldsJson))
            .ToListAsync(ct);

        if (!string.IsNullOrWhiteSpace(membership.EffectiveRoleCode))
        {
            return await ResolveExplicitRoleAsync(
                membership.EffectiveRoleCode.Trim(),
                targetTenantId,
                allowedByPermissionId,
                groupRestrictions,
                codeToResource,
                knownResources,
                ct
            );
        }

        return await ResolveInheritedRolesAsync(
            adminId,
            targetTenantId,
            now,
            allowedByPermissionId,
            groupRestrictions,
            codeToResource,
            knownResources,
            ct
        );
    }

    private async Task<TenantMembershipSecurityContext> ResolveInheritedRolesAsync(
        Guid adminId,
        Guid targetTenantId,
        DateTime now,
        IReadOnlyDictionary<Guid, string> allowedByPermissionId,
        IReadOnlyList<KeyValuePair<string, string>> groupRestrictions,
        IReadOnlyDictionary<string, string> codeToResource,
        IReadOnlySet<string> knownResources,
        CancellationToken ct
    )
    {
        var directRoles = await _db
            .UserRoles.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(ar =>
                ar.UserId == adminId
                && ar.IsActive
                && !ar.IsDeleted
                && (ar.ExpiresAt == null || ar.ExpiresAt > now)
                && !ar.Role.IsDeleted
                && ar.Role.IsActive
            )
            .Select(ar => new
            {
                ar.Role.Code,
                ar.Role.IsTenantSuperAdmin,
                PermissionGrants = ar
                    .Role.RolePermissions.Where(rp =>
                        !rp.IsDeleted
                        && !rp.Permission.IsDeleted
                        && rp.Permission.IsActive
                        && !rp.Permission.PlatformOnly
                    )
                    .Select(rp => new RolePermissionGrant(
                        ar.Role.Id,
                        rp.PermissionId,
                        rp.Permission.Resource,
                        rp.Permission.Action,
                        rp.ScopeOverride,
                        rp.RestrictedFieldsJson,
                        rp.RecordScope,
                        ar.Role.Code
                    ))
                    .ToList(),
            })
            .ToListAsync(ct);

        var groupRoles = await _db
            .UserGroupMemberships.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(aug =>
                aug.UserId == adminId
                && !aug.IsDeleted
                && aug.UserGroup.IsActive
                && !aug.UserGroup.IsDeleted
                && (aug.UserGroup.TenantId == null || aug.UserGroup.TenantId == targetTenantId)
            )
            .SelectMany(aug =>
                aug.UserGroup.UserGroupRoles.Where(ugr =>
                    !ugr.IsDeleted && !ugr.Role.IsDeleted && ugr.Role.IsActive
                )
            )
            .Select(ugr => new
            {
                ugr.Role.Code,
                ugr.Role.IsTenantSuperAdmin,
                PermissionGrants = ugr
                    .Role.RolePermissions.Where(rp =>
                        !rp.IsDeleted
                        && !rp.Permission.IsDeleted
                        && rp.Permission.IsActive
                        && !rp.Permission.PlatformOnly
                    )
                    .Select(rp => new RolePermissionGrant(
                        ugr.Role.Id,
                        rp.PermissionId,
                        rp.Permission.Resource,
                        rp.Permission.Action,
                        rp.ScopeOverride,
                        rp.RestrictedFieldsJson,
                        rp.RecordScope,
                        ugr.Role.Code
                    ))
                    .ToList(),
            })
            .ToListAsync(ct);

        var roleCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var grants = new List<RolePermissionGrant>();

        foreach (var role in directRoles.Concat(groupRoles))
        {
            if (ExcludedPlatformSuperAdminCodes.Contains(role.Code) || role.IsTenantSuperAdmin)
            {
                continue;
            }

            roleCodes.Add(role.Code);
            grants.AddRange(role.PermissionGrants);
        }

        var (permissions, permissionScopes, restrictedFields, permissionRecordScopes, boundGrants) =
            BuildAllowedSecurityContext(
                grants,
                targetTenantId,
                allowedByPermissionId,
                groupRestrictions,
                codeToResource,
                knownResources
            );

        return new TenantMembershipSecurityContext(
            roleCodes.ToList(),
            permissions,
            permissionScopes,
            restrictedFields,
            permissionRecordScopes,
            boundGrants
        );
    }
}
