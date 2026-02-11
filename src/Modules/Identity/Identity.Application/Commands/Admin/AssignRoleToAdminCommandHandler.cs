using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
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
    : ICommandHandler<AssignRoleToAdminCommand, bool>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IRoleAuditService _auditService;
    private readonly IAdminPermissionCache _permissionCache;

    public AssignRoleToAdminCommandHandler(
        IAdminRepository adminRepository,
        IRoleRepository roleRepository,
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IUnitOfWork unitOfWork,
        IRoleAuditService auditService,
        IAdminPermissionCache permissionCache
    )
    {
        _adminRepository = adminRepository;
        _roleRepository = roleRepository;
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _permissionCache = permissionCache;
    }

    public async Task<Result<bool>> Handle(AssignRoleToAdminCommand request, CancellationToken ct)
    {
        var adminId = _idEncryption.TryDecrypt(request.AdminId);
        if (!adminId.HasValue)
            return Error.NotFound("Admin not found");

        var roleId = _idEncryption.TryDecrypt(request.RoleId);
        if (!roleId.HasValue)
            return Error.NotFound("Role not found");

        Guid? tenantId = null;
        if (!string.IsNullOrEmpty(request.TenantId))
        {
            tenantId = _idEncryption.TryDecrypt(request.TenantId);
            if (!tenantId.HasValue)
                return Error.NotFound("Tenant not found");
        }

        var admin = await _adminRepository.GetByIdAsync(adminId.Value, ct);
        if (admin == null)
            return Error.NotFound("Admin not found");

        var role = await _roleRepository.GetByIdAsync(roleId.Value, ct);
        if (role == null)
            return Error.NotFound("Role not found");

        if (tenantId.HasValue)
        {
            var tenant = await _tenantRepository.GetByIdAsync(tenantId.Value, ct);
            if (tenant == null)
                return Error.NotFound("Tenant not found");
        }

        // SECURITY: Role-Tenant compatibility validation
        // Tenant-specific roles can only be assigned to their own tenant
        // Global roles (TenantId = null) can be assigned to any tenant
        if (role.TenantId.HasValue && role.TenantId != tenantId)
        {
            return Error.Validation(
                $"Role '{role.Code}' is tenant-specific and can only be assigned within tenant '{role.TenantId}'"
            );
        }

        // SECURITY: If role is tenant-specific, assignment must specify same tenant
        if (role.TenantId.HasValue && !tenantId.HasValue)
        {
            return Error.Validation(
                $"Role '{role.Code}' is tenant-specific and requires a tenant assignment"
            );
        }

        // SECURITY: Privilege escalation prevention
        // Admins can only assign roles with permissions they already possess
        // SuperAdmin bypasses this check
        if (!_currentUser.HasRole("SUPER_ADMIN"))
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
                    $"Cannot assign role '{role.Code}' (priority {role.Priority}) as it has equal or higher priority than your best role (priority {assignerBestPriority})"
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
                        $"Cannot assign role with permission '{permission}' that you don't possess"
                    );
                }
            }
        }

        var adminWithRoles = await _adminRepository.GetWithRolesAsync(adminId.Value, ct);
        if (
            adminWithRoles?.AdminRoles.Any(ar =>
                ar.RoleId == roleId.Value && ar.TenantId == tenantId
            ) == true
        )
        {
            return Error.Conflict("Role already assigned to this admin for this tenant");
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
