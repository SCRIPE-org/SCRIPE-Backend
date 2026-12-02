using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Behaviors;
using Identity.Application.DTOs.Account;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Services;

/// <summary>
/// Shared capability-catalog and least-privilege enforcement helpers for Personal Access Tokens
/// and account authority delegation. Ensures Tenant users never receive Platform-only scopes
/// and requested scopes never exceed caller effective permissions.
/// </summary>
internal static partial class AccountScopePolicyHelper
{
    internal sealed record CallerCapabilityContext(
        bool IsPlatformAdmin,
        HashSet<string> EffectivePermissions,
        HashSet<string> PlatformOnlyCodes,
        IReadOnlyList<AccountPatScopeOptionDto> ScopeCatalog
    );

    internal static async Task<CallerCapabilityContext> ResolveCallerCapabilitiesAsync(
        Admin? admin,
        ICurrentUser currentUser,
        IPermissionRepository? permissionRepository,
        ITenantPermissionRepository? tenantPermissionRepository,
        CancellationToken ct
    )
    {
        var isPlatformAdmin = admin is not null
            ? (!admin.TenantId.HasValue || admin.TenantId.Value == Guid.Empty)
            : (!currentUser.TenantId.HasValue || currentUser.TenantId.Value == Guid.Empty);

        var platformOnlyCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var catalogMap = new Dictionary<string, Permission>(StringComparer.OrdinalIgnoreCase);

        if (permissionRepository is not null)
        {
            var catalog = (await permissionRepository.GetFilteredAsync(null, null, ct)) ?? [];
            foreach (var perm in catalog)
            {
                if (perm is null)
                    continue;
                catalogMap[perm.PermissionCode] = perm;
                if (perm.PlatformOnly)
                    platformOnlyCodes.Add(perm.PermissionCode);
            }

            var explicitPlatformCodes =
                (await permissionRepository.GetPlatformOnlyCodesAsync(ct)) ?? [];
            foreach (var code in explicitPlatformCodes)
            {
                if (!string.IsNullOrWhiteSpace(code))
                    platformOnlyCodes.Add(code);
            }
        }

        HashSet<Guid>? tenantLicensedIds = null;
        if (
            !isPlatformAdmin
            && admin?.TenantId is Guid tenantId
            && tenantId != Guid.Empty
            && tenantPermissionRepository is not null
        )
        {
            var ids = await tenantPermissionRepository.GetPermissionIdsForTenantAsync(tenantId, ct);
            tenantLicensedIds = ids is null ? [] : [.. ids];
        }

        var effectiveCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (admin is not null)
        {
            var now = DateTime.UtcNow;
            var activeRolePermissions = admin
                .AdminRoles.Where(ar =>
                    ar.IsActive
                    && !ar.IsDeleted
                    && (!ar.ExpiresAt.HasValue || ar.ExpiresAt > now)
                    && ar.Role is not null
                    && !ar.Role.IsDeleted
                )
                .SelectMany(ar => ar.Role!.RolePermissions)
                .Where(rp => !rp.IsDeleted && rp.Permission is not null && !rp.Permission.IsDeleted)
                .ToList();

            var restrictedResources = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var rp in activeRolePermissions)
            {
                if (ParseStringListJson(rp.RestrictedFieldsJson).Count > 0)
                {
                    restrictedResources.Add(rp.Permission!.Resource);
                }
            }

            if (admin.GroupRestrictions is { Count: > 0 })
            {
                var codeToResource =
                    catalogMap.Count > 0
                        ? catalogMap.ToDictionary(
                            static kvp => kvp.Key,
                            static kvp => kvp.Value.Resource,
                            StringComparer.OrdinalIgnoreCase
                        )
                        : null;
                var knownResources =
                    catalogMap.Count > 0
                        ? catalogMap
                            .Values.Select(static p => p.Resource)
                            .ToHashSet(StringComparer.OrdinalIgnoreCase)
                        : null;
                foreach (var (codeKey, fieldsJson) in admin.GroupRestrictions)
                {
                    if (ParseStringListJson(fieldsJson).Count == 0)
                        continue;
                    var res = PermissionResourceNormalizer.ExtractResource(
                        codeKey,
                        codeToResource,
                        knownResources
                    );
                    if (!string.IsNullOrWhiteSpace(res))
                        restrictedResources.Add(res);
                }
            }

            var ownScopedCodes = activeRolePermissions
                .GroupBy(rp => rp.Permission!.PermissionCode, StringComparer.OrdinalIgnoreCase)
                .Where(g =>
                    g.All(rp =>
                        string.Equals(rp.ScopeOverride, "own", StringComparison.OrdinalIgnoreCase)
                    )
                )
                .Select(g => g.Key)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var rp in activeRolePermissions)
            {
                var perm = rp.Permission!;
                if (
                    !isPlatformAdmin
                    && (perm.PlatformOnly || platformOnlyCodes.Contains(perm.PermissionCode))
                )
                    continue;

                if (
                    !isPlatformAdmin
                    && tenantLicensedIds is not null
                    && !tenantLicensedIds.Contains(perm.Id)
                )
                {
                    continue;
                }

                // Restrictive role/group field restrictions or "own" scope overrides cannot be
                // exported into unscoped PATs or delegated tokens without boundary enforcement.
                if (
                    ownScopedCodes.Contains(perm.PermissionCode)
                    || restrictedResources.Contains(perm.Resource)
                    || currentUser.RestrictedFields.ContainsKey(perm.Resource)
                )
                {
                    continue;
                }

                effectiveCodes.Add(perm.PermissionCode);
                catalogMap.TryAdd(perm.PermissionCode, perm);
                if (perm.PlatformOnly)
                    platformOnlyCodes.Add(perm.PermissionCode);
            }

            if (
                isPlatformAdmin
                && (admin.IsSuperAdmin || admin.IsProtected || currentUser.IsSystemProtectedAdmin)
            )
            {
                foreach (var perm in catalogMap.Values)
                {
                    if (
                        !ownScopedCodes.Contains(perm.PermissionCode)
                        && !restrictedResources.Contains(perm.Resource)
                        && !currentUser.RestrictedFields.ContainsKey(perm.Resource)
                    )
                    {
                        effectiveCodes.Add(perm.PermissionCode);
                    }
                }
            }
        }

        var scopeOptions = new List<AccountPatScopeOptionDto>();
        foreach (var code in effectiveCodes)
        {
            if (catalogMap.TryGetValue(code, out var perm))
            {
                if (!isPlatformAdmin && perm.PlatformOnly)
                    continue;

                var moduleKey = !string.IsNullOrWhiteSpace(perm.RequiredModule)
                    ? perm.RequiredModule!
                    : (
                        !string.IsNullOrWhiteSpace(perm.Category)
                            ? perm.Category!
                            : ExtractModulePrefix(code)
                    );

                var nameEn = !string.IsNullOrWhiteSpace(perm.NameEn)
                    ? perm.NameEn!
                    : perm.PermissionCode;
                var nameAr = !string.IsNullOrWhiteSpace(perm.NameAr) ? perm.NameAr! : nameEn;

                scopeOptions.Add(
                    new AccountPatScopeOptionDto(
                        perm.PermissionCode,
                        nameEn,
                        moduleKey,
                        perm.DescriptionEn,
                        perm.PlatformOnly,
                        NameEn: nameEn,
                        NameAr: nameAr,
                        DescriptionEn: perm.DescriptionEn,
                        DescriptionAr: perm.DescriptionAr,
                        Category: perm.Category,
                        Resource: perm.Resource,
                        Action: perm.Action
                    )
                );
            }
            else
            {
                var isPlatCode = platformOnlyCodes.Contains(code);
                if (!isPlatformAdmin && isPlatCode)
                    continue;

                var modPrefix = ExtractModulePrefix(code);
                var dotIdx = code.LastIndexOf('.');
                var resource = dotIdx > 0 ? code[..dotIdx] : code;
                var action = dotIdx > 0 && dotIdx + 1 < code.Length ? code[(dotIdx + 1)..] : "";

                scopeOptions.Add(
                    new AccountPatScopeOptionDto(
                        code,
                        code,
                        modPrefix,
                        null,
                        isPlatCode,
                        NameEn: code,
                        NameAr: code,
                        DescriptionEn: null,
                        DescriptionAr: null,
                        Category: modPrefix,
                        Resource: resource,
                        Action: action
                    )
                );
            }
        }

        var orderedCatalog = scopeOptions
            .OrderByDescending(static s => s.IsPlatformOnly)
            .ThenBy(static s => s.ModuleKey, StringComparer.OrdinalIgnoreCase)
            .ThenBy(static s => s.Code, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new CallerCapabilityContext(
            isPlatformAdmin,
            effectiveCodes,
            platformOnlyCodes,
            orderedCatalog
        );
    }

    internal static Error Forbidden(ILocalizer l, string? code = null, string? key = null) =>
        Error.Forbidden(code ?? ErrorCodes.Forbidden, l[key ?? "auth.forbidden"]);

    internal static bool IsSystemProtectedAdmin(ICurrentUser user) =>
        !user.IsMembershipContext && !user.IsPersonalAccessToken && user.IsSystemProtectedAdmin;

    internal static bool HasPermission(ICurrentUser user, string permission) =>
        user.HasPermission(permission);

    internal static bool HasPermissionForTenant(
        ICurrentUser user,
        string permission,
        Guid? tenantId
    ) => user.HasPermissionForTenant(permission, tenantId);

    internal static bool CanAccessTenant(ICurrentUser user, Guid tenantId) =>
        user.CanAccessTenant(tenantId);

    internal static int ScopeRank(string? scope) =>
        scope?.Trim().ToLowerInvariant() switch
        {
            "own" => 0,
            "own_tenant" => 1,
            "hierarchy" or "context_tenant" => 2,
            "all_tenants" or "all" or "global" => 3,
            _ => 1,
        };
}
