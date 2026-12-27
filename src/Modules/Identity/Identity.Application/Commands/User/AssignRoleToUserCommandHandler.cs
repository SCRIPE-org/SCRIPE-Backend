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
/// Handler for assign role to user command
/// </summary>
public sealed class AssignRoleToUserCommandHandler
    : IRequestHandler<AssignRoleToUserCommand, Result<bool>>
{
    private readonly IUserRepository _userRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IDataScopeService _dataScopeService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IRoleAuditService _auditService;
    private readonly IUserPermissionCache _permissionCache;
    private readonly ILocalizer _l;
    private readonly INavigationCacheStampService? _navCacheStampService;
    private readonly ILogger<AssignRoleToUserCommandHandler>? _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="AssignRoleToUserCommandHandler"/> class.
    /// </summary>
    public AssignRoleToUserCommandHandler(
        IUserRepository userRepository,
        IRoleRepository roleRepository,
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IDataScopeService dataScopeService,
        IIdentityUnitOfWork unitOfWork,
        IRoleAuditService auditService,
        IUserPermissionCache permissionCache,
        ILocalizer localizer,
        INavigationCacheStampService? navCacheStampService = null,
        ILogger<AssignRoleToUserCommandHandler>? logger = null
    )
    {
        _userRepository = userRepository;
        _roleRepository = roleRepository;
        _tenantRepository = tenantRepository;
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
    /// Handles the assign role to user operation.
    /// </summary>
    public async Task<Result<bool>> Handle(AssignRoleToUserCommand request, CancellationToken ct)
    {
        var userId = _idEncryption.TryDecrypt(request.UserId);
        if (!userId.HasValue)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));

        var roleId = _idEncryption.TryDecrypt(request.RoleId);
        if (!roleId.HasValue)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));

        Guid? tenantId = null;
        if (!string.IsNullOrEmpty(request.TenantId))
        {
            tenantId = _idEncryption.TryDecrypt(request.TenantId);
            if (!tenantId.HasValue)
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        var user = await _userRepository.GetByIdAsync(userId.Value, ct);
        if (user == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));

        var role = await _roleRepository.GetByIdAsync(roleId.Value, ct);
        if (role == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));

        if (tenantId.HasValue)
        {
            var tenant = await _tenantRepository.GetByIdAsync(tenantId.Value, ct);
            if (tenant == null)
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        // SECURITY: Role-Tenant compatibility validation
        // Tenant-specific roles can only be assigned to their own tenant
        // Global roles (TenantId = null) can be assigned to any tenant
        if (role.TenantId.HasValue && role.TenantId != tenantId)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["role.fallbackMustBeSameTenant"]
            );
        }

        // SECURITY: SYSTEM_SUPER_USER role is exclusive to the protected system user
        if (
            role.Code == "SYSTEM_SUPER_USER"
            && !(user.IsProtected && user.IsSuperUser && user.TenantId == null)
        )
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["role.protectedRoleExclusive"]);
        }

        // SECURITY: If role is tenant-specific, assignment must specify same tenant
        if (role.TenantId.HasValue && !tenantId.HasValue)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["role.fallbackMustBeSameTenant"]
            );
        }

        // Keep direct role assignment aligned with group, creation, sync, and transfer
        // paths. The shared guard calculates priority and permission ownership from the
        // same active, non-deleted, non-expired assignments.
        if (!_currentUser.IsSystemProtectedUser)
        {
            var privilegeCheck = await RoleAssignabilityGuard.ValidateAgainstCallerPrivilegeAsync(
                _roleRepository,
                _userRepository,
                _currentUser,
                [role],
                _l,
                ct
            );
            if (privilegeCheck.IsFailure)
                return Result.Failure<bool>(privilegeCheck.Error);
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

        var userWithRoles = await _userRepository.GetWithRolesAsync(userId.Value, ct);
        if (
            userWithRoles?.UserRoles.Any(ar =>
                ar.RoleId == roleId.Value && ar.TenantId == tenantId
            ) == true
        )
        {
            return Error.Conflict(ErrorCodes.RoleAlreadyAssigned, _l["role.alreadyAssigned"]);
        }

        var userRole = new UserRole
        {
            Id = Guid.NewGuid(),
            UserId = userId.Value,
            RoleId = roleId.Value,
            TenantId = tenantId,
            InheritToChildren = request.InheritToChildren,
            ExpiresAt = request.ExpiresAt,
            AssignedBy = _currentUser.Id,
            CreatedAt = DateTime.UtcNow,
            IsActive = true,
        };

        _userRepository.AddUserRole(userRole);
        await _unitOfWork.SaveChangesAsync(ct);

        // Audit log the role assignment
        await _auditService.LogRoleAssignmentAsync(
            new RoleAssignmentAuditEvent(
                UserId: userId.Value,
                RoleId: roleId.Value,
                TenantId: tenantId,
                InheritToChildren: request.InheritToChildren,
                ExpiresAt: request.ExpiresAt,
                AssignedBy: _currentUser.Id,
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
