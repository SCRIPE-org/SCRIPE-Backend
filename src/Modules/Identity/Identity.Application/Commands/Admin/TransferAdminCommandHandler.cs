using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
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
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ICurrentUser _currentUser;
    private readonly ITenantGuardianService _guardianService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly ILocalizer _l;

    public TransferAdminCommandHandler(
        IAdminRepository adminRepository,
        ITenantRepository tenantRepository,
        IRoleRepository roleRepository,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ICurrentUser currentUser,
        ITenantGuardianService guardianService,
        IAdminPermissionCache permissionCache,
        ILocalizer localizer
    )
    {
        _adminRepository = adminRepository;
        _tenantRepository = tenantRepository;
        _roleRepository = roleRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _currentUser = currentUser;
        _guardianService = guardianService;
        _permissionCache = permissionCache;
        _l = localizer;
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
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        // Security: Prevent accessing admins from other tenants
        // Note: Since we ignored filters, we MUST manually verify tenant access if not super admin
        // But the Controller/Policy already ensures only authorized users reach here.
        // For extra safety:
        if (_currentUser.TenantId.HasValue && admin.TenantId != _currentUser.TenantId)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        // Note: SuperAdmin status is handled automatically by the isSuperAdmin calculation below.
        // If transferring to a Tenant, isSuperAdmin becomes false.
        // If transferring to System (null tenant), isSuperAdmin becomes true.

        // 2. Validate Target Tenant (Optional - could be null for System)
        Identity.Domain.Entities.Tenant? targetTenant = null;
        if (!string.IsNullOrEmpty(request.TargetTenantId))
        {
            var decryptedTenantId = _idEncryption.Decrypt(request.TargetTenantId);
            targetTenant = await _tenantRepository.GetByIdAsync(decryptedTenantId, ct);

            if (targetTenant == null)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
            }

            if (admin.TenantId == targetTenant.Id)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["validation.invalidValue", new { field = _l.Entity("tenant") }]
                );
            }
        }
        else
        {
            // System Admin Transfer (No Tenant)
            if (!_currentUser.IsSystemProtectedAdmin)
            {
                return Error.Validation(ErrorCodes.Forbidden, _l["auth.forbidden"]);
            }
        }

        // 3. Validate Target Role
        var decryptedRoleId = _idEncryption.Decrypt(request.TargetRoleId);
        var targetRole = await _roleRepository.GetByIdAsync(decryptedRoleId, ct);

        if (targetRole == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));
        }

        // Validate Role belongs to Target Tenant (or is System/Global if System Admin)
        if (targetTenant != null)
        {
            // Moving to a Tenant
            if (targetRole.TenantId != targetTenant.Id && targetRole.TenantId != null)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["role.fallbackMustBeSameTenant"]
                );
            }
        }
        else
        {
            // Moving to System
            if (targetRole.TenantId != null)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["role.fallbackMustBeSameTenant"]
                );
            }
        }

        // Guardian validation: block transfer of protected or last super admin
        var targetTenantId = targetTenant?.Id ?? Guid.Empty;
        var guardianResult = await _guardianService.ValidateAdminTransfer(
            decryptedAdminId,
            targetTenantId,
            ct
        );
        if (guardianResult.IsFailure)
        {
            return guardianResult;
        }

        // Start Transaction to ensure atomicity
        await _unitOfWork.BeginTransactionAsync(ct);

        try
        {
            // 4. Perform Transfer
            var oldTenantId = admin.TenantId;

            // Step 1: Hard delete all existing roles (direct DB operation)
            await _adminRepository.RemoveAllRolesAsync(admin.Id, ct);

            // Step 2: Determine new Username (KEEP ORIGINAL AS REQUESTED)
            // User requested: "username must still the same"
            var newUsername = admin.Username;

            // Check if username exists (sanity check, though unlikely to change if keeping same)
            // Only check if we are moving to a context where it might conflict (e.g. if we were un-prefixing)
            // Since we are keeping it as-is, and it's already unique in the system, this check is less critical
            // but good for safety if the target tenant somehow has a conflict (e.g. manual DB insert).
            // However, since we are NOT changing the username, checking if "admin.Username" exists
            // will return true (itself!). We must exclude self.
            if (await _adminRepository.UsernameExistsAsync(newUsername, admin.Id, ct))
            {
                await _unitOfWork.RollbackTransactionAsync(ct);
                return Error.Conflict(
                    ErrorCodes.AlreadyExists,
                    _l["validation.unique", new { field = _l["fields.username"] }]
                );
            }

            // Step 3: Direct Update Admin (TenantId + IsSuperAdmin + Username)
            // Auto-set IsSuperAdmin = true if moving to System (TargetTenant is null)
            var isSuperAdmin = targetTenant == null;

            await _adminRepository.UpdateDirectAsync(
                admin.Id,
                targetTenant?.Id,
                isSuperAdmin,
                newUsername,
                ct
            );

            // Step 4: Direct Insert new AdminRole via DbSet (NOT via navigation property!)
            // This is the KEY fix: we insert directly to AdminRoles table,
            // avoiding any ChangeTracker interaction with the Admin entity.
            // TenantId should be the NEW tenant (or null for System).
            await _adminRepository.AddRoleDirectAsync(
                admin.Id,
                targetRole.Id,
                targetTenant?.Id,
                ct
            );

            // Step 5: Commit Transaction
            // Note: AddRoleDirectAsync internally calls SaveChanges for the insert.
            // But we still need to commit the outer transaction to finalize RemoveAllRolesAsync and UpdateDirectAsync.
            await _unitOfWork.CommitTransactionAsync(ct);

            // Recalculate cached flags for both source and target tenants
            await _guardianService.RecalculateLastSuperAdminFlags(oldTenantId, ct);
            if (targetTenant != null)
            {
                await _guardianService.RecalculateLastSuperAdminFlags(targetTenant.Id, ct);
            }

            // 6. Log Audit (after commit)
            await _auditService.WriteLogAsync(
                new AuditLog
                {
                    EventType = "Transfer",
                    EntityType = "Admin",
                    EntityId = request.AdminId,
                    Metadata =
                        $"{{ \"details\": \"Transferred admin from tenant {oldTenantId} to {targetTenant?.Id}\" }}",
                    UserId = _currentUser.Id,
                    Username = _currentUser.Username,
                    IsAdmin = _currentUser.IsAdmin,
                    Timestamp = DateTime.UtcNow,
                },
                ct
            );

            // Invalidate the admin's permission cache — their entire role set has changed
            _permissionCache.InvalidateAdmin(decryptedAdminId);

            return Result.Success();
        }
        catch (Exception ex) when (ex.GetType().Name == "DbUpdateConcurrencyException")
        {
            await _unitOfWork.RollbackTransactionAsync(ct);
            // ... (rest is same)

            // Reload entity
            var currentAdmin = await _adminRepository.GetByIdIgnoreFiltersAsync(
                decryptedAdminId,
                ct
            );
            if (currentAdmin == null)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
            }

            return Error.Conflict(ErrorCodes.ConcurrencyConflict, _l["system.internalError"]);
        }
        catch (Exception)
        {
            await _unitOfWork.RollbackTransactionAsync(ct);
            throw;
        }
    }
}
