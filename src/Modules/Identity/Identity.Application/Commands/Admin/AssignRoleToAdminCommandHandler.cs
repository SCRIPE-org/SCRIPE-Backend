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
/// Handler for assign role to admin command
/// </summary>
public sealed class AssignRoleToAdminCommandHandler
    : IRequestHandler<AssignRoleToAdminCommand, Result<bool>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IDataScopeService _dataScopeService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IRoleAuditService _auditService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly ILocalizer _l;
    private readonly INavigationCacheStampService? _navCacheStampService;
    private readonly ILogger<AssignRoleToAdminCommandHandler>? _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="AssignRoleToAdminCommandHandler"/> class.
    /// </summary>
    public AssignRoleToAdminCommandHandler(
        IAdminRepository adminRepository,
        IRoleRepository roleRepository,
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IDataScopeService dataScopeService,
        IIdentityUnitOfWork unitOfWork,
        IRoleAuditService auditService,
        IAdminPermissionCache permissionCache,
        ILocalizer localizer,
        INavigationCacheStampService? navCacheStampService = null,
        ILogger<AssignRoleToAdminCommandHandler>? logger = null
    )
    {
        _adminRepository = adminRepository;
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
    /// Handles the assign role to admin operation.
    /// </summary>
    public async Task<Result<bool>> Handle(AssignRoleToAdminCommand request, CancellationToken ct)
    {
        var adminId = _idEncryption.TryDecrypt(request.AdminId);
        if (!adminId.HasValue)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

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

        var admin = await _adminRepository.GetByIdAsync(adminId.Value, ct);
        if (admin == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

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

        // SECURITY: SYSTEM_SUPER_ADMIN role is exclusive to the protected system admin
        if (
            role.Code == "SYSTEM_SUPER_ADMIN"
            && !(admin.IsProtected && admin.IsSuperAdmin && admin.TenantId == null)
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
        if (!_currentUser.IsSystemProtectedAdmin)
        {
            var privilegeCheck = await RoleAssignabilityGuard.ValidateAgainstCallerPrivilegeAsync(
                _roleRepository,
                _adminRepository,
                _currentUser,
                [role],
                _l,
                ct
            );
            if (privilegeCheck.IsFailure)
                return Result.Failure<bool>(privilegeCheck.Error);
        }

        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "admins.assign_roles",
            ct
        );
        if (
            !AdminMutationScopeGuard.CanMutateRoleTenant(
                _currentUser,
                tenantId,
                accessibleTenantIds
            )
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("roleAssignment"));
        }

        var adminWithRoles = await _adminRepository.GetWithRolesAsync(adminId.Value, ct);
        if (
            adminWithRoles?.AdminRoles.Any(ar =>
                ar.RoleId == roleId.Value && ar.TenantId == tenantId
            ) == true
        )
        {
            return Error.Conflict(ErrorCodes.RoleAlreadyAssigned, _l["role.alreadyAssigned"]);
        }

        var adminRole = new AdminRole
        {
            Id = Guid.NewGuid(),
            AdminId = adminId.Value,
            RoleId = roleId.Value,
            TenantId = tenantId,
            InheritToChildren = request.InheritToChildren,
            ExpiresAt = request.ExpiresAt,
            AssignedBy = _currentUser.Id,
            CreatedAt = DateTime.UtcNow,
            IsActive = true,
        };

        _adminRepository.AddAdminRole(adminRole);
        await _unitOfWork.SaveChangesAsync(ct);

        // Audit log the role assignment
        await _auditService.LogRoleAssignmentAsync(
            new RoleAssignmentAuditEvent(
                AdminId: adminId.Value,
                RoleId: roleId.Value,
                TenantId: tenantId,
                InheritToChildren: request.InheritToChildren,
                ExpiresAt: request.ExpiresAt,
                AssignedBy: _currentUser.Id,
                OccurredAt: DateTime.UtcNow
            ),
            ct
        );

        // Invalidate the admin's permission cache and personal navigation stamp across child scopes
        _permissionCache.InvalidateAdmin(adminId.Value);
        await WorkspaceEntryPolicySecurityHelper.TryBumpPersonalNavigationCacheAsync(
            _navCacheStampService,
            adminId.Value,
            _logger
        );

        return true;
    }
}
