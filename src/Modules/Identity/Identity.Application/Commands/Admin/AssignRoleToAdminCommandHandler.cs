using Identity.Application.Abstractions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Events;
using Identity.Domain.Interfaces;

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
        ILocalizer localizer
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
    }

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
        if (role.Code == "SYSTEM_SUPER_ADMIN" && !(admin.IsProtected && admin.IsSuperAdmin && admin.TenantId == null))
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                _l["role.protectedRoleExclusive"]
            );
        }

        // SECURITY: If role is tenant-specific, assignment must specify same tenant
        if (role.TenantId.HasValue && !tenantId.HasValue)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["role.fallbackMustBeSameTenant"]
            );
        }

        // SECURITY: Privilege escalation prevention
        // Admins can only assign roles with permissions they already possess
        // System Protected Admin bypasses this check
        if (!_currentUser.IsSystemProtectedAdmin)
        {
            var currentAdminWithRoles = await _adminRepository.GetWithRolesAsync(
                _currentUser.Id!.Value,
                ct
            );

            // Priority-based check: Can't assign roles with equal or higher priority
            // Lower Priority number = higher privilege (0 is highest)
            var assignerBestPriority =
                currentAdminWithRoles
                    ?.AdminRoles.Where(ar => ar.IsActive && !ar.IsDeleted)
                    .Where(ar => !ar.ExpiresAt.HasValue || ar.ExpiresAt > DateTime.UtcNow)
                    .Select(ar => ar.Role.Priority)
                    .DefaultIfEmpty(int.MaxValue)
                    .Min() ?? int.MaxValue;

            if (role.Priority <= assignerBestPriority)
            {
                return Error.Forbidden(
                    ErrorCodes.RoleInsufficientPriority,
                    _l[
                        "role.insufficientPriority",
                        new { priority = role.Priority, minPriority = assignerBestPriority }
                    ]
                );
            }

            // Permission-based check: Can't assign roles with permissions you don't have
            var currentPermissions =
                currentAdminWithRoles
                    ?.AdminRoles.Where(ar => ar.IsActive)
                    .SelectMany(ar =>
                        ar.Role.RolePermissions.Select(rp => rp.Permission.PermissionCode)
                    )
                    .ToHashSet() ?? [];

            var roleToAssign = await _roleRepository.GetWithPermissionsAsync(roleId.Value, ct);
            var rolePermissions =
                roleToAssign?.RolePermissions.Select(rp => rp.Permission.PermissionCode) ?? [];

            foreach (var permission in rolePermissions)
            {
                if (!currentPermissions.Contains(permission))
                {
                    return Error.Forbidden(
                        ErrorCodes.PermissionEscalation,
                        _l["role.permissionEscalation", new { permission }]
                    );
                }
            }
        }

        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "admins.assign_roles",
            ct
        );
        if (!AdminMutationScopeGuard.CanMutateRoleTenant(
            _currentUser,
            tenantId,
            accessibleTenantIds
        ))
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

        admin.AdminRoles.Add(adminRole);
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

        // Invalidate the admin's permission cache — they now have new permissions from this role
        _permissionCache.InvalidateAdmin(adminId.Value);

        return true;
    }
}
