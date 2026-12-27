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

namespace Identity.Application.Commands.User;

/// <summary>
/// Handler for syncing user roles using Nuke &amp; Pave pattern.
/// Replaces individual add/remove operations for reliability and clean audit trails.
/// </summary>
public sealed partial class SyncUserRolesCommandHandler
    : IRequestHandler<SyncUserRolesCommand, Result<bool>>
{
    private readonly IUserRepository _userRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IDataScopeService _dataScopeService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IRoleAuditService _auditService;
    private readonly ITenantGuardianService _guardianService;
    private readonly IUserPermissionCache _permissionCache;
    private readonly ILocalizer _l;
    private readonly INavigationCacheStampService? _navCacheStampService;
    private readonly ILogger<SyncUserRolesCommandHandler>? _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="SyncUserRolesCommandHandler"/> class.
    /// </summary>
    public SyncUserRolesCommandHandler(
        IUserRepository userRepository,
        IRoleRepository roleRepository,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IDataScopeService dataScopeService,
        IIdentityUnitOfWork unitOfWork,
        IRoleAuditService auditService,
        ITenantGuardianService guardianService,
        IUserPermissionCache permissionCache,
        ILocalizer localizer,
        INavigationCacheStampService? navCacheStampService = null,
        ILogger<SyncUserRolesCommandHandler>? logger = null
    )
    {
        _userRepository = userRepository;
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
    /// Synchronizes an operator's role assignments within a tenant scope using a transactional replace.
    /// </summary>
    public async Task<Result<bool>> Handle(SyncUserRolesCommand request, CancellationToken ct)
    {
        // 0. Decrypt ScopeTenantId
        Guid? scopeTenantId = null;
        if (!string.IsNullOrEmpty(request.ScopeTenantId))
        {
            scopeTenantId = _idEncryption.TryDecrypt(request.ScopeTenantId);
            if (!scopeTenantId.HasValue)
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        // 1. Decrypt and validate User ID
        var userId = _idEncryption.TryDecrypt(request.UserId);
        if (!userId.HasValue)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));

        // 2. Fetch user with current roles (for audit diff)
        var user = await _userRepository.GetWithRolesAsync(userId.Value, ct);
        if (user == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));

        // GetWithRolesAsync uses IgnoreQueryFilters — without this check, any user holding the
        // ordinary users.assign_roles permission could nuke-and-pave another tenant's user's
        // roles (including wiping them entirely via an empty assignment list). Mirrors
        // TransferUserCommandHandler's "Security: Prevent accessing users from other tenants"
        // check. See SCRIPE_System_Recovery_Master_Ledger.md NEW-P0-7.
        if (_currentUser.TenantId.HasValue)
        {
            if (user.TenantId != _currentUser.TenantId)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
            }
        }
        else if (!_currentUser.IsSystemProtectedUser)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
        }

        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "users.assign_roles",
            ct
        );
        if (
            !UserMutationScopeGuard.CanMutateRoleTenant(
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
            user,
            scopeTenantId,
            ct
        );
        if (resolveResult.IsFailure)
            return resolveResult.Error;

        var decryptedAssignments = resolveResult.Value;

        // 5. Calculate Diff for Audit (Filter current roles by scope first!)
        var currentScopeRoles = user
            .UserRoles.Where(ar => ar.IsActive && !ar.IsDeleted)
            .Where(ar => ar.TenantId == scopeTenantId); // Only compare against roles in this scope

        var currentRoleIds = currentScopeRoles.Select(ar => ar.RoleId).ToHashSet();
        var newRoleIds = decryptedAssignments.Select(a => a.RoleId).ToHashSet();

        var addedRoleIds = newRoleIds.Except(currentRoleIds).ToList();
        var removedRoleIds = currentRoleIds.Except(newRoleIds).ToList();

        if (user.IsProtected && !_currentUser.IsSystemProtectedUser)
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);
        }

        if (removedRoleIds.Count > 0 && !_currentUser.IsSystemProtectedUser)
        {
            var removedRoles = await _roleRepository.GetByIdsAsync(removedRoleIds, ct);
            var guardResult = await RoleAssignabilityGuard.ValidateAgainstCallerPrivilegeAsync(
                _roleRepository,
                _userRepository,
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

        // Guardian validation: check if removing super user role from last super user
        foreach (var removedRoleId in removedRoleIds)
        {
            var guardianResult = await _guardianService.ValidateUserRoleRemoval(
                userId.Value,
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
                await _userRepository.RemoveRolesByScopeAsync(
                    userId.Value,
                    scopeTenantId,
                    cancellationToken
                );

                // 8. PAVE: Insert new roles directly
                if (decryptedAssignments.Count > 0)
                {
                    var newUserRoles = decryptedAssignments
                        .Select(a => new UserRole
                        {
                            Id = Guid.NewGuid(),
                            UserId = userId.Value,
                            RoleId = a.RoleId,
                            TenantId = a.TenantId,
                            InheritToChildren = a.InheritToChildren,
                            AssignedBy = _currentUser.Id,
                            CreatedAt = DateTime.UtcNow,
                            IsActive = true,
                        })
                        .ToList();

                    await _userRepository.AddRolesDirectAsync(newUserRoles, cancellationToken);
                }

                return true;
            },
            ct
        );

        if (txResult.IsFailure)
            return txResult;

        // Post-commit: Recalculate cached flags after role changes
        await _guardianService.RecalculateLastSuperUserFlags(scopeTenantId, ct);

        // Post-commit: Audit Log
        await _auditService.LogUserRolesSyncAsync(
            new UserRolesSyncAuditEvent(
                UserId: userId.Value,
                AddedRoleIds: addedRoleIds,
                RemovedRoleIds: removedRoleIds,
                PerformedBy: _currentUser.Id,
                OccurredAt: DateTime.UtcNow
            ),
            ct
        );

        // Post-commit: Invalidate the user's permission cache — their roles and/or inheritance changed
        _permissionCache.InvalidateUser(userId.Value);
        await WorkspaceEntryPolicySecurityHelper.TryBumpPersonalNavigationCacheAsync(
            _navCacheStampService,
            userId.Value,
            _logger
        );

        return true;
    }
}
