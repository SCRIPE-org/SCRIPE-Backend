using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Events;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Handler for syncing admin roles using Nuke &amp; Pave pattern.
/// Replaces individual add/remove operations for reliability and clean audit trails.
/// </summary>
public sealed partial class SyncAdminRolesCommandHandler
    : IRequestHandler<SyncAdminRolesCommand, Result<bool>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IDataScopeService _dataScopeService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IRoleAuditService _auditService;
    private readonly ITenantGuardianService _guardianService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly ILocalizer _l;
    private readonly INavigationCacheStampService? _navCacheStampService;
    private readonly ILogger<SyncAdminRolesCommandHandler>? _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="SyncAdminRolesCommandHandler"/> class.
    /// </summary>
    public SyncAdminRolesCommandHandler(
        IAdminRepository adminRepository,
        IRoleRepository roleRepository,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IDataScopeService dataScopeService,
        IIdentityUnitOfWork unitOfWork,
        IRoleAuditService auditService,
        ITenantGuardianService guardianService,
        IAdminPermissionCache permissionCache,
        ILocalizer localizer,
        INavigationCacheStampService? navCacheStampService = null,
        ILogger<SyncAdminRolesCommandHandler>? logger = null
    )
    {
        _adminRepository = adminRepository;
        _roleRepository = roleRepository;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _dataScopeService = dataScopeService;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _guardianService = guardianService;
        _permissionCache = permissionCache;
        _l = localizer;
        _navCacheStampService = navCacheStampService;
        _logger = logger;
    }

    /// <summary>
    /// Synchronizes an administrator's role assignments within a tenant scope using a transactional replace.
    /// </summary>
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

        // GetWithRolesAsync uses IgnoreQueryFilters — without this check, any admin holding the
        // ordinary admins.assign_roles permission could nuke-and-pave another tenant's admin's
        // roles (including wiping them entirely via an empty assignment list). Mirrors
        // TransferAdminCommandHandler's "Security: Prevent accessing admins from other tenants"
        // check. See SCRIPE_System_Recovery_Master_Ledger.md NEW-P0-7.
        if (_currentUser.TenantId.HasValue)
        {
            if (admin.TenantId != _currentUser.TenantId)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
            }
        }
        else if (!_currentUser.IsSystemProtectedAdmin)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "admins.assign_roles",
            ct
        );
        if (
            !AdminMutationScopeGuard.CanMutateRoleTenant(
                _currentUser,
                scopeTenantId,
                accessibleTenantIds
            )
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("roleAssignment"));
        }

        var resolveResult = await ValidateAndResolveAssignmentsAsync(
            request,
            admin,
            scopeTenantId,
            ct
        );
        if (resolveResult.IsFailure)
            return resolveResult.Error;

        var decryptedAssignments = resolveResult.Value;

        // 5. Calculate Diff for Audit (Filter current roles by scope first!)
        var currentScopeRoles = admin
            .AdminRoles.Where(ar => ar.IsActive && !ar.IsDeleted)
            .Where(ar => ar.TenantId == scopeTenantId); // Only compare against roles in this scope

        var currentRoleIds = currentScopeRoles.Select(ar => ar.RoleId).ToHashSet();
        var newRoleIds = decryptedAssignments.Select(a => a.RoleId).ToHashSet();

        var addedRoleIds = newRoleIds.Except(currentRoleIds).ToList();
        var removedRoleIds = currentRoleIds.Except(newRoleIds).ToList();

        if (admin.IsProtected && !_currentUser.IsSystemProtectedAdmin)
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);
        }

        if (removedRoleIds.Count > 0 && !_currentUser.IsSystemProtectedAdmin)
        {
            var removedRoles = await _roleRepository.GetByIdsAsync(removedRoleIds, ct);
            var guardResult = await RoleAssignabilityGuard.ValidateAgainstCallerPrivilegeAsync(
                _roleRepository,
                _adminRepository,
                _currentUser,
                removedRoles,
                _l,
                ct
            );
            if (guardResult.IsFailure)
            {
                return Result.Failure<bool>(guardResult.Error);
            }
        }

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
        var txResult = await _unitOfWork.ExecuteInTransactionAsync<Result<bool>>(
            async (cancellationToken) =>
            {
                // 7. NUKE: Remove existing roles SCOPED to the target tenant (or global)
                await _adminRepository.RemoveRolesByScopeAsync(
                    adminId.Value,
                    scopeTenantId,
                    cancellationToken
                );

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
            },
            ct
        );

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

        // Post-commit: Invalidate the admin's permission cache — their roles and/or inheritance changed
        _permissionCache.InvalidateAdmin(adminId.Value);
        await WorkspaceEntryPolicySecurityHelper.TryBumpPersonalNavigationCacheAsync(
            _navCacheStampService,
            adminId.Value,
            _logger
        );

        return true;
    }
}
