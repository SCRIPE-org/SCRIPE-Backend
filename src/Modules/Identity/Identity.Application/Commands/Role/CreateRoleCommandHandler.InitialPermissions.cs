using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Services;
using Identity.Domain.Events;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Partial helper for <see cref="CreateRoleCommandHandler"/> handling initial permission
/// step-up authorization, fail-closed validation, cache invalidation, and audit logging.
/// </summary>
public sealed partial class CreateRoleCommandHandler
{
    private async Task<
        Result<(
            List<(
                Guid PermissionId,
                string? Scope,
                List<string>? Restrictions,
                string? RecordScope
            )> Assignments,
            HashSet<string> PermissionCodes
        )>
    > ResolveAndAuthorizeInitialPermissionsAsync(
        CreateRoleCommand request,
        Guid? targetTenantId,
        CancellationToken ct
    )
    {
        if (!request.HasInitialPermissions)
        {
            return (
                new List<(
                    Guid PermissionId,
                    string? Scope,
                    List<string>? Restrictions,
                    string? RecordScope
                )>(),
                new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            );
        }

        if (!_currentUser.HasPermissionForTenant("roles.manage_permissions", targetTenantId))
        {
            return AccountScopePolicyHelper.Forbidden(_l);
        }

        if (!_currentUser.Id.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, _l["auth.unauthorized"]);
        }

        if (_sudoService is null)
        {
            return Error.Problem(
                ErrorCodes.InternalError,
                "Sudo verification service is unavailable."
            );
        }

        var outcome = await _sudoService.ValidateCurrentSessionElevationAsync(
            _currentUser.Id.Value,
            request.StepUpToken,
            ct
        );
        if (!outcome.IsValid)
        {
            return Error.Forbidden(
                outcome.FailureCode ?? "Identity.SudoRequired",
                outcome.FailureMessage
                    ?? "Cryptographic Sudo elevation is required for this security operation."
            );
        }

        if (
            _permissionRepository is null
            || _tenantPermissionRepository is null
            || _requiredFields is null
        )
        {
            return Error.Problem(
                ErrorCodes.InternalError,
                "Role permission assignment services are unavailable."
            );
        }

        return await RolePermissionAssignmentValidator.ValidateAndResolveAsync(
            targetTenantId,
            request.Permissions,
            request.PermissionIds,
            _currentUser,
            _idEncryption,
            _permissionRepository,
            _tenantPermissionRepository,
            _requiredFields,
            _l,
            ct
        );
    }

    private async Task PublishInitialPermissionSideEffectsAsync(
        Guid createdRoleId,
        Guid? tenantId,
        IReadOnlyList<(
            Guid PermissionId,
            string? Scope,
            List<string>? Restrictions,
            string? RecordScope
        )> validAssignments,
        CancellationToken ct
    )
    {
        if (validAssignments.Count == 0)
            return;

        _permissionCache?.InvalidateByRole(createdRoleId);

        if (_cacheService is not null)
        {
            var rolesPrefix = Core.Application.Caching.TenantCacheScope.BuildScopedPrefix(
                tenantId,
                "Roles:"
            );
            var permissionsPrefix = Core.Application.Caching.TenantCacheScope.BuildScopedPrefix(
                tenantId,
                "Permissions:"
            );
            await _cacheService.RemoveByPrefixAsync(rolesPrefix, ct);
            await _cacheService.RemoveByPrefixAsync(permissionsPrefix, ct);
        }

        await WorkspaceEntryPolicySecurityHelper.BumpRoleNavigationCacheAsync(
            _navCacheStampService,
            tenantId,
            ct
        );

        if (_roleAuditService is not null && _currentUser.Id is Guid actorId)
        {
            await _roleAuditService.LogPermissionsChangeAsync(
                new RolePermissionsAuditEvent(
                    RoleId: createdRoleId,
                    AddedPermissionIds: validAssignments.Select(a => a.PermissionId).ToList(),
                    RemovedPermissionIds: [],
                    ModifiedBy: actorId,
                    OccurredAt: DateTime.UtcNow
                ),
                ct
            );
        }
    }
}
