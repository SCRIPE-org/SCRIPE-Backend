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
            var rolePermissions = admin
                .AdminRoles.Where(ar => ar.IsActive && !ar.IsDeleted && ar.Role is not null && !ar.Role.IsDeleted)
                .SelectMany(ar => ar.Role!.RolePermissions)
                .Where(rp => !rp.IsDeleted && rp.Permission is not null && !rp.Permission.IsDeleted)
                .Select(rp => rp.Permission!);

            foreach (var perm in rolePermissions)
            {
                if (!isPlatformAdmin && (perm.PlatformOnly || platformOnlyCodes.Contains(perm.PermissionCode)))
                    continue;

                if (
                    !isPlatformAdmin
                    && tenantLicensedIds is not null
                    && !tenantLicensedIds.Contains(perm.Id)
                )
                {
                    continue;
                }

                effectiveCodes.Add(perm.PermissionCode);
                catalogMap.TryAdd(perm.PermissionCode, perm);
                if (perm.PlatformOnly)
                    platformOnlyCodes.Add(perm.PermissionCode);
            }

            if (isPlatformAdmin && (admin.IsSuperAdmin || admin.IsProtected || currentUser.IsSystemProtectedAdmin))
            {
                foreach (var perm in catalogMap.Values)
                {
                    effectiveCodes.Add(perm.PermissionCode);
                }
            }
        }

        if (effectiveCodes.Count == 0 && currentUser.Permissions is not null)
        {
            foreach (var code in currentUser.Permissions)
            {
                if (string.IsNullOrWhiteSpace(code))
                    continue;
                if (!isPlatformAdmin && platformOnlyCodes.Contains(code))
                    continue;
                effectiveCodes.Add(code);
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
                    : (!string.IsNullOrWhiteSpace(perm.Category) ? perm.Category! : ExtractModulePrefix(code));

                var nameEn = !string.IsNullOrWhiteSpace(perm.NameEn) ? perm.NameEn! : perm.PermissionCode;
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

    internal static bool TryValidateRequestedPermissions(
        IReadOnlyList<string>? requested,
        CallerCapabilityContext capability,
        bool defaultToReadOnlyWhenNull,
        out List<string> normalized,
        out Error? error
    )
    {
        normalized = [];
        error = null;

        if (requested is null || requested.Count == 0)
        {
            if (defaultToReadOnlyWhenNull)
            {
                normalized = capability
                    .EffectivePermissions.Where(static c =>
                        c.EndsWith(".view", StringComparison.OrdinalIgnoreCase)
                        || c.EndsWith(".read", StringComparison.OrdinalIgnoreCase)
                    )
                    .OrderBy(static c => c, StringComparer.OrdinalIgnoreCase)
                    .Take(5)
                    .ToList();

                if (normalized.Count == 0)
                {
                    normalized = capability
                        .EffectivePermissions.OrderBy(static c => c, StringComparer.OrdinalIgnoreCase)
                        .Take(3)
                        .ToList();
                }
            }

            if (normalized.Count == 0)
            {
                error = Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "At least one authorized permission scope is required."
                );
                return false;
            }

            return true;
        }

        foreach (var raw in requested)
        {
            var code = raw?.Trim();
            if (string.IsNullOrWhiteSpace(code))
                continue;

            if (code == "*" || code.EndsWith(".*", StringComparison.Ordinal))
            {
                error = Error.Forbidden(
                    "Identity.InsufficientPermissions",
                    "Wildcard permission scopes are prohibited; select explicit least-privilege permissions."
                );
                return false;
            }

            if (!capability.IsPlatformAdmin && capability.PlatformOnlyCodes.Contains(code))
            {
                error = Error.Forbidden(
                    "Identity.PlatformScopeDenied",
                    $"Scope '{code}' belongs to the Platform Control Plane and cannot be requested by a Tenant administrator."
                );
                return false;
            }

            if (!capability.EffectivePermissions.Contains(code))
            {
                error = Error.Forbidden(
                    "Identity.InsufficientPermissions",
                    $"Least-privilege violation: caller does not hold permission '{code}'."
                );
                return false;
            }

            if (!normalized.Contains(code, StringComparer.OrdinalIgnoreCase))
                normalized.Add(code);
        }

        if (normalized.Count == 0)
        {
            error = Error.Validation(
                ErrorCodes.ValidationFailed,
                "At least one valid permission scope is required."
            );
            return false;
        }

        return true;
    }

}
