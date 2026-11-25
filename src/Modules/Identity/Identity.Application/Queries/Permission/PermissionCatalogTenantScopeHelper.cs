using Core.Application.Abstractions;
using Identity.Application.DTOs.Permission;
using PermissionEntity = Identity.Domain.Entities.Permission;

namespace Identity.Application.Queries.Permission;

/// <summary>
/// Shared tenant-scoping filter for permission catalog queries.
/// Strips <c>PlatformOnly</c> permissions and filters by live tenant feature flags
/// for tenant-bound, drilled-in, or standing-membership callers while preserving
/// the full catalog only for authenticated tenantless host principals and
/// failing closed on null or unauthenticated callers.
/// </summary>
internal static class PermissionCatalogTenantScopeHelper
{
    internal static async Task<IReadOnlyList<PermissionEntity>> FilterCatalogForCallerAsync(
        IEnumerable<PermissionEntity> permissions,
        ICurrentUser? currentUser,
        IFeatureChecker? featureChecker,
        IPermissionCatalogCache? permissionCatalog,
        CancellationToken ct
    )
    {
        var items = permissions as IReadOnlyList<PermissionEntity> ?? permissions.ToList();
        if (!TryResolveTenantFilterContext(currentUser, out var activeTenantId))
        {
            return items;
        }

        if (activeTenantId is null)
        {
            return Array.Empty<PermissionEntity>();
        }

        return await FilterForExplicitTenantAsync(
            items,
            activeTenantId.Value,
            featureChecker,
            permissionCatalog,
            ct
        );
    }

    internal static async Task<IReadOnlyList<PermissionEntity>> FilterForExplicitTenantAsync(
        IEnumerable<PermissionEntity> permissions,
        Guid tenantId,
        IFeatureChecker? featureChecker,
        IPermissionCatalogCache? permissionCatalog,
        CancellationToken ct
    )
    {
        if (tenantId == Guid.Empty || featureChecker is null || permissionCatalog is null)
        {
            return Array.Empty<PermissionEntity>();
        }

        var nonPlatform = permissions.Where(p => !p.PlatformOnly).ToList();
        if (nonPlatform.Count == 0)
        {
            return Array.Empty<PermissionEntity>();
        }

        var allowedCodes = await permissionCatalog.FilterFeatureEnabledPermissionsAsync(
            nonPlatform.Select(p => $"{p.Resource}.{p.Action}"),
            featureChecker,
            tenantId,
            allowPlatformOnly: false,
            ct
        );

        return nonPlatform
            .Where(p => allowedCodes.Contains($"{p.Resource}.{p.Action}"))
            .ToList();
    }

    internal static async Task<IReadOnlyList<PermissionResponse>> FilterResponsesForCallerAsync(
        IReadOnlyList<PermissionResponse> responses,
        ICurrentUser? currentUser,
        IFeatureChecker? featureChecker,
        IPermissionCatalogCache? permissionCatalog,
        CancellationToken ct
    )
    {
        if (!TryResolveTenantFilterContext(currentUser, out var activeTenantId))
        {
            return responses;
        }

        if (activeTenantId is null || featureChecker is null || permissionCatalog is null)
        {
            return Array.Empty<PermissionResponse>();
        }

        var nonPlatform = responses.Where(p => !p.PlatformOnly).ToList();
        if (nonPlatform.Count == 0)
        {
            return Array.Empty<PermissionResponse>();
        }

        var allowedCodes = await permissionCatalog.FilterFeatureEnabledPermissionsAsync(
            nonPlatform.Select(p => p.Code),
            featureChecker,
            activeTenantId.Value,
            allowPlatformOnly: false,
            ct
        );

        return nonPlatform.Where(p => allowedCodes.Contains(p.Code)).ToList();
    }

    internal static bool TryResolveTenantFilterContext(
        ICurrentUser? currentUser,
        out Guid? activeTenantId
    )
    {
        if (currentUser is null || !currentUser.IsAuthenticated)
        {
            // Fail closed when caller identity is missing or unauthenticated rather than
            // treating null/unauthenticated callers as an authenticated tenantless Host.
            activeTenantId = null;
            return true;
        }

        var tenantId = currentUser.EffectiveTenantId ?? currentUser.TenantId;
        if (!currentUser.IsMembershipContext && (tenantId is null || tenantId == Guid.Empty))
        {
            activeTenantId = null;
            return false;
        }

        activeTenantId = tenantId is { } validTenantId && validTenantId != Guid.Empty
            ? validTenantId
            : null;
        return true;
    }
}
