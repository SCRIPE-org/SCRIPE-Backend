using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Handler for transferring admin to another tenant
/// </summary>
public sealed class TransferAdminCommandHandler : ICommandHandler<TransferAdminCommand>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ICurrentUser _currentUser;

    public TransferAdminCommandHandler(
        IAdminRepository adminRepository,
        ITenantRepository tenantRepository,
        IRoleRepository roleRepository,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork,
        IAuditService auditService,
        ICurrentUser currentUser
    )
    {
        _adminRepository = adminRepository;
        _tenantRepository = tenantRepository;
        _roleRepository = roleRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _currentUser = currentUser;
    }

    public async Task<Result> Handle(TransferAdminCommand request, CancellationToken ct)
    {
        // 1. Validate Admin
        var decryptedAdminId = _idEncryption.Decrypt(request.AdminId);
        
        // Critical: Must load roles to clear them properly
        var admin = await _adminRepository.GetWithRolesAsync(decryptedAdminId, ct);
        
        if (admin == null)
        {
            return Error.NotFound("Admin not found");
        }

        // Security: Prevent accessing admins from other tenants
        if (_currentUser.TenantId.HasValue && admin.TenantId != _currentUser.TenantId)
        {
             return Error.NotFound("Admin not found");
        }

        if (admin.IsSuperAdmin)
        {
            return Error.Validation("Cannot transfer a Super Admin");
        }

        // 2. Validate Target Tenant (Optional - could be null for System)
        Identity.Domain.Entities.Tenant? targetTenant = null;
        if (!string.IsNullOrEmpty(request.TargetTenantId))
        {
            var decryptedTenantId = _idEncryption.Decrypt(request.TargetTenantId);
            targetTenant = await _tenantRepository.GetByIdAsync(decryptedTenantId, ct);

            if (targetTenant == null)
            {
                return Error.NotFound("Target tenant not found");
            }

            if (admin.TenantId == targetTenant.Id)
            {
                return Error.Validation("Admin is already in the target tenant");
            }
        }
        else
        {
            // System Admin Transfer (No Tenant)
             if (!_currentUser.IsSuperAdmin)
             {
                 return Error.Validation("Only Super Admins can promote to System Admins");
             }
        }

        // 3. Validate Target Role
        var decryptedRoleId = _idEncryption.Decrypt(request.TargetRoleId);
        var targetRole = await _roleRepository.GetByIdAsync(decryptedRoleId, ct);

        if (targetRole == null)
        {
             return Error.NotFound("Target role not found");
        }

        // Validate Role belongs to Target Tenant (or is System/Global if System Admin)
        if (targetTenant != null)
        {
             // Moving to a Tenant
             if (targetRole.TenantId != targetTenant.Id && targetRole.TenantId != null) 
             {
                  return Error.Validation("Selected role does not belong to the target tenant");
             }
        }
        else
        {
             // Moving to System
             if (targetRole.TenantId != null)
             {
                  return Error.Validation("Cannot assign a tenant-scoped role to a System Admin");
             }
        }

        // 4. Perform Transfer
        var oldTenantId = admin.TenantId;
        
        // Remove all existing roles
        admin.AdminRoles.Clear();
        
        // Assign new selected role
        admin.AdminRoles.Add(new AdminRole
        {
            Id = Guid.NewGuid(),
            AdminId = admin.Id,
            RoleId = targetRole.Id,
            CreatedAt = DateTime.UtcNow,
            IsActive = true,
            InheritToChildren = true // Default to true or pass from frontend?
        });

        // Update Tenant ID (Null if System)
        admin.TenantId = targetTenant?.Id;
        
        // Update Username prefix (System_User -> Tenant_User)
        // Extract original username part without prefix
        var originalUsername = admin.Username;
        var nameParts = originalUsername.Split('_', 2);
        var baseUsername = nameParts.Length == 2 ? nameParts[1] : originalUsername;

        if (targetTenant != null)
        {
            admin.Username = $"{targetTenant.Code}_{baseUsername}";
        }
        else
        {
             // Moving to System (No Tenant) - remove prefix
             admin.Username = baseUsername;
        }

        // Check if new username exists
        if (await _adminRepository.UsernameExistsAsync(admin.Username, admin.Id, ct))
        {
            return Error.Conflict($"Username '{admin.Username}' already exists in target tenant");
        }

        // 5. Save Changes
        await _unitOfWork.SaveChangesAsync(ct);

        // 6. Log Audit
        await _auditService.WriteLogAsync(new AuditLog
        {
            EventType = "Transfer",
            EntityType = "Admin",
            EntityId = request.AdminId,
            Metadata = $"{{ \"details\": \"Transferred admin from tenant {oldTenantId} to {targetTenant.Id}\" }}",
            UserId = _currentUser.Id,
            Username = _currentUser.Username,
            IsAdmin = _currentUser.IsAdmin,
            Timestamp = DateTime.UtcNow
        }, ct);

        return Result.Success();
    }
}
