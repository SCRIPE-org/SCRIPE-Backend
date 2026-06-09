using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Events;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Handler for syncing admin roles using Nuke & Pave pattern.
/// Replaces individual add/remove operations for reliability and clean audit trails.
/// </summary>
public sealed class SyncAdminRolesCommandHandler : IRequestHandler<SyncAdminRolesCommand, Result<bool>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IRoleAuditService _auditService;
    private readonly ITenantGuardianService _guardianService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly ILocalizer _l;

    public SyncAdminRolesCommandHandler(
        IAdminRepository adminRepository,
        IRoleRepository roleRepository,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IIdentityUnitOfWork unitOfWork,
        IRoleAuditService auditService,
        ITenantGuardianService guardianService,
        IAdminPermissionCache permissionCache,
        ILocalizer localizer
    )
    {
        _adminRepository = adminRepository;
        _roleRepository = roleRepository;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _guardianService = guardianService;
        _permissionCache = permissionCache;
        _l = localizer;
    }

    public async Task<Result<bool>> Handle(SyncAdminRolesCommand request, CancellationToken ct)
    {
        // 0. Decrypt ScopeTenantId
        Guid? scopeTenantId = null;
        if (!string.IsNullOrEmpty(request.ScopeTenantId))
        {
            scopeTenantId = _idEncryption.TryDecrypt(request.ScopeTenantId);
            if (!scopeTenantId.HasValue)
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        // 1. Decrypt and validate Admin ID
        var adminId = _idEncryption.TryDecrypt(request.AdminId);
        if (!adminId.HasValue)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        // 2. Fetch admin with current roles (for audit diff)
        var admin = await _adminRepository.GetWithRolesAsync(adminId.Value, ct);
        if (admin == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        // 3. Decrypt and validate all incoming RoleIds
        var requestedAssignments =
            new List<(Guid RoleId, Guid? TenantId, bool InheritToChildren)>();
        foreach (var assignment in request.Assignments)
        {
            var roleId = _idEncryption.TryDecrypt(assignment.RoleId);
            if (!roleId.HasValue)
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));

            Guid? tenantId = null;
            if (!string.IsNullOrEmpty(assignment.TenantId))
            {
                tenantId = _idEncryption.TryDecrypt(assignment.TenantId);
                if (!tenantId.HasValue)
                    return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
            }

            // Scope Validation: Ensure assignment matches the requested scope
            if (tenantId != scopeTenantId)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["role.fallbackMustBeSameTenant"]
                );
            }

            requestedAssignments.Add((roleId.Value, tenantId, assignment.InheritToChildren));
        }

        var rolesById = (await _roleRepository.GetByIdsAsync(
                requestedAssignments.Select(assignment => assignment.RoleId).Distinct(),
                ct
            ))
            .ToDictionary(role => role.Id);

        var decryptedAssignments =
            new List<(Guid RoleId, Guid? TenantId, bool InheritToChildren)>();
        var seenAssignmentKeys = new HashSet<(Guid RoleId, Guid? TenantId)>();
        foreach (var (roleId, tenantId, inheritToChildren) in requestedAssignments)
        {
            if (!rolesById.TryGetValue(roleId, out var role))
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));

            // Validate role-tenant compatibility
            if (role.TenantId.HasValue && role.TenantId != tenantId)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["role.fallbackMustBeSameTenant"]
                );
            }

            if (!seenAssignmentKeys.Add((roleId, tenantId)))
                continue;

            decryptedAssignments.Add((roleId, tenantId, inheritToChildren));

            // SECURITY: SYSTEM_SUPER_ADMIN role is exclusive to the protected system admin
            if (role.Code == "SYSTEM_SUPER_ADMIN" && !(admin.IsProtected && admin.IsSuperAdmin && admin.TenantId == null))
            {
                return Error.Forbidden(
                    ErrorCodes.Forbidden,
                    _l["role.protectedRoleExclusive"]
                );
            }
        }

        // ... (Privilege Check ignored for brevity in this snippet as it remains same) ...

        // 4. Privilege Escalation Check (skip for System Protected Admin)
        if (!_currentUser.IsSystemProtectedAdmin)
        {
            var currentAdminWithRoles = await _adminRepository.GetWithRolesAsync(
                _currentUser.Id!.Value,
                ct
            );
            var assignerBestPriority =
                currentAdminWithRoles
                    ?.AdminRoles.Where(ar => ar.IsActive && !ar.IsDeleted)
                    .Where(ar => !ar.ExpiresAt.HasValue || ar.ExpiresAt > DateTime.UtcNow)
                    .Select(ar => ar.Role.Priority)
                    .DefaultIfEmpty(int.MaxValue)
                    .Min() ?? int.MaxValue;

            foreach (var (roleId, _, _) in decryptedAssignments)
            {
                var roleToCheck = rolesById[roleId];
                // Allow assigning roles with EQUAL priority (e.g., System Admin assigning System Admin)
                // Only block if role priority is strictly BETTER (lower number) than assigner's best
                if (roleToCheck.Priority < assignerBestPriority)
                {
                    return Error.Forbidden(
                        ErrorCodes.RoleInsufficientPriority,
                        _l[
                            "role.insufficientPriority",
                            new
                            {
                                priority = roleToCheck.Priority,
                                minPriority = assignerBestPriority,
                            }
                        ]
                    );
                }
            }
        }

        // 5. Calculate Diff for Audit (Filter current roles by scope first!)
        var currentScopeRoles = admin
            .AdminRoles.Where(ar => ar.IsActive && !ar.IsDeleted)
            .Where(ar => ar.TenantId == scopeTenantId); // Only compare against roles in this scope

        var currentRoleIds = currentScopeRoles.Select(ar => ar.RoleId).ToHashSet();
        var newRoleIds = decryptedAssignments.Select(a => a.RoleId).ToHashSet();

        var addedRoleIds = newRoleIds.Except(currentRoleIds).ToList();
        var removedRoleIds = currentRoleIds.Except(newRoleIds).ToList();

        // Guardian validation: check if removing super admin role from last super admin
        foreach (var removedRoleId in removedRoleIds)
        {
            var guardianResult = await _guardianService.ValidateAdminRoleRemoval(
                adminId.Value,
                removedRoleId,
                ct
            );
            if (guardianResult.IsFailure)
            {
                return Result.Failure<bool>(guardianResult.Error);
            }
        }

        // 6. Execute in retriable transaction
        var txResult = await _unitOfWork.ExecuteInTransactionAsync<Result<bool>>(async (cancellationToken) =>
        {
            // 7. NUKE: Remove existing roles SCOPED to the target tenant (or global)
            await _adminRepository.RemoveRolesByScopeAsync(adminId.Value, scopeTenantId, cancellationToken);

            // 8. PAVE: Insert new roles directly
            if (decryptedAssignments.Count > 0)
            {
                var newAdminRoles = decryptedAssignments
                    .Select(a => new AdminRole
                    {
                        Id = Guid.NewGuid(),
                        AdminId = adminId.Value,
                        RoleId = a.RoleId,
                        TenantId = a.TenantId,
                        InheritToChildren = a.InheritToChildren,
                        AssignedBy = _currentUser.Id,
                        CreatedAt = DateTime.UtcNow,
                        IsActive = true,
                    })
                    .ToList();

                await _adminRepository.AddRolesDirectAsync(newAdminRoles, cancellationToken);
            }

            return true;
        }, ct);

        if (txResult.IsFailure)
            return txResult;

        // Post-commit: Recalculate cached flags after role changes
        await _guardianService.RecalculateLastSuperAdminFlags(scopeTenantId, ct);

        // Post-commit: Audit Log
        await _auditService.LogAdminRolesSyncAsync(
            new AdminRolesSyncAuditEvent(
                AdminId: adminId.Value,
                AddedRoleIds: addedRoleIds,
                RemovedRoleIds: removedRoleIds,
                PerformedBy: _currentUser.Id,
                OccurredAt: DateTime.UtcNow
            ),
            ct
        );

        // Post-commit: Invalidate the admin's permission cache — their roles have been completely replaced
        _permissionCache.InvalidateAdmin(adminId.Value);

        return true;
    }
}
