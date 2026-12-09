using Core.Application.Abstractions;
using WorkManagement.Domain.Entities;

namespace WorkManagement.Application.Queries;

/// <summary>
/// Shared tenant-ownership and "own" permission-scope access checks for WorkItem handlers.
/// </summary>
internal static class WorkItemAccessGuard
{
    /// <summary>
    /// Verifies that the caller either operates inside an active tenant context or is a Super Admin.
    /// </summary>
    internal static bool HasTenantListAccess(ICurrentUser currentUser) =>
        currentUser.TenantId.HasValue || currentUser.IsSuperAdmin;

    /// <summary>
    /// Verifies that the caller can access the target WorkItem's tenant scope.
    /// Tenant-scoped principals may access only rows matching their tenant; tenantless Super Admins
    /// without <c>X-Tenant-Context</c> drill-down may access only platform-level (<c>TenantId == null</c>)
    /// rows and fail closed on tenant-owned rows.
    /// </summary>
    internal static bool CanAccessTenant(ICurrentUser currentUser, WorkItem entity) =>
        CanAccessTenant(currentUser.TenantId, currentUser.IsSuperAdmin, entity);

    /// <summary>
    /// Overload accepting explicit tenant/super-admin values so handlers that keep
    /// <c>ICurrentUser.IsSuperAdmin</c> visible at the handler boundary share the exact same check.
    /// </summary>
    internal static bool CanAccessTenant(Guid? tenantId, bool isSuperAdmin, WorkItem entity) =>
        tenantId.HasValue
            ? entity.TenantId == tenantId
            : (isSuperAdmin && !entity.TenantId.HasValue);

    /// <summary>
    /// Resolves the actor ID filter when <paramref name="permissionCode"/> is scoped to "own".
    /// Super Admins and the system protected admin bypass "own" narrowing; missing/empty actor
    /// IDs fail closed to <see cref="Guid.Empty"/>.
    /// </summary>
    internal static Guid? ResolveOwnActorFilter(ICurrentUser currentUser, string permissionCode)
    {
        if (currentUser.IsSuperAdmin || currentUser.IsSystemProtectedAdmin)
        {
            return null;
        }

        if (
            currentUser.PermissionScopes is not null
            && currentUser.PermissionScopes.TryGetValue(permissionCode, out var scope)
            && string.Equals(scope?.Trim(), "own", StringComparison.OrdinalIgnoreCase)
        )
        {
            return currentUser.Id is { } actorId && actorId != Guid.Empty ? actorId : Guid.Empty;
        }

        return null;
    }

    /// <summary>
    /// Enforces "own" permission-scope ownership on a single WorkItem entity, allowing access
    /// only when the caller is the creator (<see cref="WorkItem.CreatedBy"/>) or assignee
    /// (<see cref="WorkItem.AssignedToId"/>).
    /// </summary>
    internal static bool CanAccessOwnScope(
        ICurrentUser currentUser,
        string permissionCode,
        WorkItem entity
    )
    {
        if (ResolveOwnActorFilter(currentUser, permissionCode) is not Guid actorId)
        {
            return true;
        }

        return actorId != Guid.Empty
            && (entity.AssignedToId == actorId || entity.CreatedBy == actorId);
    }

    /// <summary>
    /// Enforces <see cref="IEntityReadAuthorizer"/> against the owning entity pair when a
    /// <see cref="WorkItem"/> is bound to another module's record (e.g. HRMS staff or Academy athlete).
    /// Standalone tasks with no owner pass; half-populated pairs and unauthorized/missing owners
    /// fail closed.
    /// </summary>
    internal static async Task<bool> CanAccessOwnerAsync(
        IEntityReadAuthorizer? ownerAuthorizer,
        WorkItem entity,
        CancellationToken ct = default
    )
    {
        var hasType = !string.IsNullOrWhiteSpace(entity.OwnerEntityTypeKey);
        var hasId = entity.OwnerEntityId is { } oid && oid != Guid.Empty;

        if (!hasType && !hasId)
            return true;

        if (!hasType || !hasId || ownerAuthorizer is null)
            return false;

        if (
            entity.OwnerEntityTypeKey!.Equals(
                "workmanagement.work-item",
                StringComparison.OrdinalIgnoreCase
            )
            && entity.OwnerEntityId == entity.Id
        )
        {
            return false;
        }

        return await ownerAuthorizer.CanReadAsync(
            entity.OwnerEntityTypeKey!,
            entity.OwnerEntityId!.Value,
            ct
        );
    }
}
