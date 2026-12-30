using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Events;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.User;

/// <summary>
/// Handler for remove role from user command
/// </summary>
public sealed class RemoveRoleFromUserCommandHandler
    : IRequestHandler<RemoveRoleFromUserCommand, Result<bool>>
{
    private readonly IUserRepository _userRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IDataScopeService _dataScopeService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IRoleAuditService _auditService;
    private readonly IUserPermissionCache _permissionCache;
    private readonly ILocalizer _l;
    private readonly INavigationCacheStampService? _navCacheStampService;
    private readonly ILogger<RemoveRoleFromUserCommandHandler>? _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="RemoveRoleFromUserCommandHandler"/> class.
    /// </summary>
    public RemoveRoleFromUserCommandHandler(
        IUserRepository userRepository,
        IRoleRepository roleRepository,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IDataScopeService dataScopeService,
        IIdentityUnitOfWork unitOfWork,
        IRoleAuditService auditService,
        IUserPermissionCache permissionCache,
        ILocalizer localizer,
        INavigationCacheStampService? navCacheStampService = null,
        ILogger<RemoveRoleFromUserCommandHandler>? logger = null
    )
    {
        _userRepository = userRepository;
        _roleRepository = roleRepository;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _dataScopeService = dataScopeService;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _permissionCache = permissionCache;
        _l = localizer;
        _navCacheStampService = navCacheStampService;
        _logger = logger;
    }

    /// <summary>
    /// Handles the remove role from user operation.
    /// </summary>
    public async Task<Result<bool>> Handle(RemoveRoleFromUserCommand request, CancellationToken ct)
    {
        var userId = _idEncryption.TryDecrypt(request.UserId);
        var roleId = _idEncryption.TryDecrypt(request.RoleId);
        Guid? tenantId = null;
        if (!string.IsNullOrEmpty(request.TenantId))
        {
            var decryptedTenantId = _idEncryption.TryDecrypt(request.TenantId);
            if (!decryptedTenantId.HasValue || decryptedTenantId.Value == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
                );
            }

            tenantId = decryptedTenantId.Value;
        }

        if (!userId.HasValue || !roleId.HasValue)
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("user") }]
            );

        var user = await _userRepository.GetWithRolesAsync(userId.Value, ct);
        if (user == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));

        // GetWithRolesAsync uses IgnoreQueryFilters — without this check, any user holding the
        // ordinary users.assign_roles permission could remove another tenant's user's role
        // assignment. Mirrors TransferUserCommandHandler's "Security: Prevent accessing users
        // from other tenants" check. See SCRIPE_System_Recovery_Master_Ledger.md NEW-P0-6.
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
            !UserMutationScopeGuard.CanMutateRoleTenant(_currentUser, tenantId, accessibleTenantIds)
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("roleAssignment"));
        }

        var assignment = user.UserRoles.FirstOrDefault(ar =>
            ar.RoleId == roleId.Value && ar.TenantId == tenantId
        );
        if (assignment == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("roleAssignment"));

        if (user.IsProtected && !_currentUser.IsSystemProtectedUser)
            return AccountScopePolicyHelper.Forbidden(_l);

        // Last SuperUser protection & caller privilege validation
        var role =
            await _roleRepository.GetByIdAsync(roleId.Value, ct)
            ?? await _roleRepository.GetByIdIgnoringFiltersAsync(roleId.Value, ct);
        if (role != null)
        {
            var guardResult = await RoleAssignabilityGuard.ValidateAgainstCallerPrivilegeAsync(
                _roleRepository,
                _userRepository,
                _currentUser,
                [role],
                _l,
                ct
            );
            if (guardResult.IsFailure)
            {
                return guardResult.Error;
            }
        }

        if (role != null && role.Code.EndsWith("_SUPER_USER", StringComparison.OrdinalIgnoreCase))
        {
            // Count other users with this role (excluding current user being modified)
            var roleUserCount = await _roleRepository.CountUsersWithRoleAsync(roleId.Value, ct);

            // If only 1 user has this role and we're removing it, block
            if (roleUserCount <= 1)
            {
                return Error.Validation(
                    ErrorCodes.RoleSystemProtected,
                    _l["role.cannotDeleteSystem"]
                );
            }
        }

        user.UserRoles.Remove(assignment);
        await _unitOfWork.SaveChangesAsync(ct);

        // Audit log the role removal
        await _auditService.LogRoleRemovalAsync(
            new RoleRemovalAuditEvent(
                UserId: userId.Value,
                RoleId: roleId.Value,
                TenantId: tenantId,
                RemovedBy: _currentUser.Id,
                OccurredAt: DateTime.UtcNow
            ),
            ct
        );

        // Invalidate the user's permission cache and personal navigation stamp across child scopes
        _permissionCache.InvalidateUser(userId.Value);
        await WorkspaceEntryPolicySecurityHelper.TryBumpPersonalNavigationCacheAsync(
            _navCacheStampService,
            userId.Value,
            _logger
        );

        return true;
    }
}
