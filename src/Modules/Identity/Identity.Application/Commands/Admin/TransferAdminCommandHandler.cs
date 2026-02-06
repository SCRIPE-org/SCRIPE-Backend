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

        // 2. Validate Target Tenant
        var decryptedTenantId = _idEncryption.Decrypt(request.TargetTenantId);
        var targetTenant = await _tenantRepository.GetByIdAsync(decryptedTenantId, ct);
        
        if (targetTenant == null)
        {
            return Error.NotFound("Target tenant not found");
        }

        if (admin.TenantId == targetTenant.Id)
        {
            return Error.Validation("Admin is already in the target tenant");
        }

        // 3. Find Default Role in Target Tenant (or System Default)
        // We need to assign at least one role valid for the new tenant
        // Strategy: 
        // - Try to find a role with code "DEFAULT" in target tenant
        // - If not found, look for "SYSTEM_DEFAULT"
        // - If neither, error out (safety)

        // Note: For now, we'll try to find a role named "Default" or similar in target tenant
        // Ideally, we should have a reliable way to get default role for a tenant
        // Let's assume there's a SYSTEM_DEFAULT role which is always valid, OR we assign the tenant's default role
        
        // BETTER: Search for a role in target tenant with IsSystem=true or just pick the first one?
        // Let's use the standard "Member" or "Default" role if we can find it by code conventions
        // Or cleaner: Fetch all roles for target tenant, pick the one with lowest priority/default flag
        
        // Simplified approach for now: Assign 'SYSTEM_DEFAULT' role which should be available to all
        // BUT 'SYSTEM_DEFAULT' might be system-only?
        // Let's look up the "Standard" role for the tenant.
        
        var targetRoles = await _roleRepository.GetByTenantAsync(targetTenant.Id, ct);
        var defaultRole = targetRoles.FirstOrDefault(r => r.NameEn.Contains("Default") || r.NameEn.Contains("Member")) 
                          ?? targetRoles.FirstOrDefault();
                          
        if (defaultRole == null)
        {
            // Fallback to searching system roles
            // Use GetByCodeAsync for SYSTEM_DEFAULT
            defaultRole = await _roleRepository.GetByCodeAsync("SYSTEM_DEFAULT", ct);
        }

        if (defaultRole == null)
        {
            return Error.Validation("No valid role found in target tenant to assign");
        }

        // 4. Perform Transfer
        var oldTenantId = admin.TenantId;
        
        // Remove all existing roles
        admin.AdminRoles.Clear();
        
        // Assign new default role
        admin.AdminRoles.Add(new AdminRole
        {
            Id = Guid.NewGuid(),
            AdminId = admin.Id,
            RoleId = defaultRole.Id,
            CreatedAt = DateTime.UtcNow,
            IsActive = true,
            InheritToChildren = true
        });

        // Update Tenant ID
        admin.TenantId = targetTenant.Id;
        
        // Update Username prefix (System_User -> Tenant_User)
        // Extract original username part without prefix
        // Prefix format is usually "TenantCode_Username"
        // We need to be careful here. 
        // If we strictly follow conventions: CurrentPrefix_BaseName -> NewPrefix_BaseName
        
        var originalUsername = admin.Username;
        var nameParts = originalUsername.Split('_', 2);
        if (nameParts.Length == 2)
        {
            admin.Username = $"{targetTenant.Code}_{nameParts[1]}";
        }
        else
        {
            // Defensive: if no underscore, just prepend new prefix? 
            // Or assume it was a system admin moving to tenant?
            admin.Username = $"{targetTenant.Code}_{originalUsername}";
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
