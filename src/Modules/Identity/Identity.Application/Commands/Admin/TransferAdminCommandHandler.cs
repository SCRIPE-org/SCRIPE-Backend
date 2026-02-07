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
        
        // Use GetByIdIgnoreFiltersAsync to avoid loading roles (cleaner for delete)
        // AND to ignore global query filters (CRITICAL for Super Admin updates)
        var admin = await _adminRepository.GetByIdIgnoreFiltersAsync(decryptedAdminId, ct);
        
        if (admin == null)
        {
            return Error.NotFound("Admin not found");
        }

        // Security: Prevent accessing admins from other tenants
        // Note: Since we ignored filters, we MUST manually verify tenant access if not super admin
        // But the Controller/Policy already ensures only authorized users reach here.
        // For extra safety:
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

        // Start Transaction to ensure atomicity
        await _unitOfWork.BeginTransactionAsync(ct);

        try
        {
            // 4. Perform Transfer
            var oldTenantId = admin.TenantId;
            
            // Hard delete all existing roles first (direct DB operation)
            await _adminRepository.RemoveAllRolesAsync(admin.Id, ct);

            // Determine new Username
            // Update Username prefix 
            var originalUsername = admin.Username;
            var nameParts = originalUsername.Split('_', 2);
            var baseUsername = nameParts.Length == 2 ? nameParts[1] : originalUsername;
            var newUsername = baseUsername;

            if (targetTenant != null)
            {
                newUsername = $"{targetTenant.Code}_{baseUsername}";
            }
            
            // Check if new username exists
            if (await _adminRepository.UsernameExistsAsync(newUsername, admin.Id, ct))
            {
                await _unitOfWork.RollbackTransactionAsync(ct);
                return Error.Conflict($"Username '{newUsername}' already exists in target tenant");
            }

            // Direct Update Admin (Bypass Change Tracker & Global Filters)
            // We do this BEFORE SaveChanges to ensure the entity is updated effectively
            await _adminRepository.UpdateDirectAsync(admin.Id, targetTenant?.Id, newUsername, ct);
            
            // Assign new selected role
            // Since we didn't load AdminRoles, the collection is empty/null.
            if (admin.AdminRoles == null) admin.AdminRoles = new List<AdminRole>();
            
            admin.AdminRoles.Add(new AdminRole
            {
                Id = Guid.NewGuid(),
                AdminId = admin.Id,
                RoleId = targetRole.Id,
                CreatedAt = DateTime.UtcNow,
                IsActive = true,
                InheritToChildren = true 
            });

            // 5. Save Changes
            // This ONLY Inserts the new AdminRole because we didn't modify Admin properties in memory.
            // (We purposely avoid setting admin.TenantId = ... to prevent ChangeTracker from generating an UPDATE handling concurrency)
            await _unitOfWork.CommitTransactionAsync(ct);

            // 6. Log Audit (after commit)
            await _auditService.WriteLogAsync(new AuditLog
            {
                EventType = "Transfer",
                EntityType = "Admin",
                EntityId = request.AdminId,
                Metadata = $"{{ \"details\": \"Transferred admin from tenant {oldTenantId} to {targetTenant?.Id}\" }}",
                UserId = _currentUser.Id,
                Username = _currentUser.Username,
                IsAdmin = _currentUser.IsAdmin,
                Timestamp = DateTime.UtcNow
            }, ct);

            return Result.Success();
        }
        catch (Exception ex) when (ex.GetType().Name == "DbUpdateConcurrencyException")
        {
            await _unitOfWork.RollbackTransactionAsync(ct);
            // ... (rest is same)
            
            // Reload entity
            var currentAdmin = await _adminRepository.GetByIdIgnoreFiltersAsync(decryptedAdminId, ct);
            if (currentAdmin == null)
            {
                return Error.NotFound("Admin was deleted by another user.");
            }

            return Error.Conflict("The admin record was modified by another user. Please refresh and try again.");
        }
        catch (Exception)
        {
            await _unitOfWork.RollbackTransactionAsync(ct);
            throw;
        }
    }
}
