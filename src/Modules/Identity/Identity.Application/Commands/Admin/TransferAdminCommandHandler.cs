using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Application.Commands;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Handler for transferring admin to another tenant
/// </summary>
public sealed partial class TransferAdminCommandHandler
    : IRequestHandler<TransferAdminCommand, Result>
{
    private readonly IAdminRepository _adminRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly ICurrentUser _currentUser;
    private readonly IDataScopeService _dataScopeService;
    private readonly ITenantGuardianService _guardianService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly ILocalizer _l;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of the <see cref="TransferAdminCommandHandler"/> class.
    /// </summary>
    public TransferAdminCommandHandler(
        IAdminRepository adminRepository,
        ITenantRepository tenantRepository,
        IRoleRepository roleRepository,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        IAuditService auditService,
        ICurrentUser currentUser,
        IDataScopeService dataScopeService,
        ITenantGuardianService guardianService,
        IAdminPermissionCache permissionCache,
        ILocalizer localizer,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _adminRepository = adminRepository;
        _tenantRepository = tenantRepository;
        _roleRepository = roleRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _currentUser = currentUser;
        _dataScopeService = dataScopeService;
        _guardianService = guardianService;
        _permissionCache = permissionCache;
        _l = localizer;
        _rlsElevation = rlsElevation;
    }

    /// <summary>
    /// Validates source and target tenants/roles and transfers the administrator within an atomic transaction.
    /// </summary>
    public async Task<Result> Handle(TransferAdminCommand request, CancellationToken ct)
    {
        // 1. Validate Admin
        var decryptedAdminIdOrNull = _idEncryption.TryDecrypt(request.AdminId);
        if (decryptedAdminIdOrNull is null)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("admin") }]
            );
        }
        var decryptedAdminId = decryptedAdminIdOrNull.Value;

        // Use GetByIdIgnoreFiltersAsync to avoid loading roles (cleaner for delete)
        // AND to ignore global query filters (CRITICAL for Super Admin updates)
        Identity.Domain.Entities.Admin? admin;
        using (
            _rlsElevation?.Begin(
                RlsElevationReason.PlatformCrossTenant,
                "TransferAdminCommandHandler.LoadSourceAdmin"
            )
        )
        {
            admin = await _adminRepository.GetByIdIgnoreFiltersAsync(decryptedAdminId, ct);
        }

        if (admin == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "admins.transfer",
            ct
        );

        // Security: Prevent accessing admins from other tenants
        // Note: Since we ignored filters, we MUST manually verify tenant access if not super admin
        // But the Controller/Policy already ensures only authorized users reach here.
        // For extra safety:
        if (
            !_currentUser.HasPermissionForTenant("admins.transfer", admin.TenantId)
            || (
                accessibleTenantIds != null
                && (!admin.TenantId.HasValue || !accessibleTenantIds.Contains(admin.TenantId.Value))
            )
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        // Note: SuperAdmin status is handled automatically by the isSuperAdmin calculation below.
        // If transferring to a Tenant, isSuperAdmin becomes false.
        // If transferring to System (null tenant), isSuperAdmin becomes true.

        var targetResult = await ValidateTransferTargetsAsync(
            request,
            admin,
            accessibleTenantIds,
            ct
        );
        if (targetResult.IsFailure)
            return targetResult.Error;

        var (targetTenant, targetRole) = targetResult.Value;

        // Execute in retriable transaction
        var oldTenantId = admin.TenantId;

        Result txResult;
        try
        {
            txResult = await _unitOfWork.ExecuteInTransactionAsync<Result>(
                async (cancellationToken) =>
                {
                    using var _ = _rlsElevation?.Begin(
                        RlsElevationReason.PlatformCrossTenant,
                        "TransferAdminCommandHandler.ExecuteTransfer"
                    );

                    // 4. Perform Transfer

                    // Step 1: Hard delete all existing roles and prior-tenant group memberships (direct DB operations)
                    await _adminRepository.RemoveAllRolesAsync(admin.Id, cancellationToken);
                    await _adminRepository.RemoveAllUserGroupsAsync(admin.Id, cancellationToken);

                    // Step 2: Determine new Username (KEEP ORIGINAL AS REQUESTED)
                    // User requested: "username must still the same"
                    var newUsername = admin.Username;

                    // Check if username exists (sanity check — exclude self)
                    if (
                        await _adminRepository.UsernameExistsAsync(
                            newUsername,
                            admin.Id,
                            cancellationToken
                        )
                    )
                    {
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
                        cancellationToken
                    );

                    // Step 4: Direct Insert new AdminRole via DbSet (NOT via navigation property!)
                    await _adminRepository.AddRoleDirectAsync(
                        admin.Id,
                        targetRole.Id,
                        targetTenant?.Id,
                        cancellationToken
                    );

                    return Result.Success();
                },
                ct
            );
        }
        catch (Exception ex) when (ex.GetType().Name == "DbUpdateConcurrencyException")
        {
            // Reload entity
            Identity.Domain.Entities.Admin? currentAdmin;
            using (
                _rlsElevation?.Begin(
                    RlsElevationReason.PlatformCrossTenant,
                    "TransferAdminCommandHandler.ReloadOnConcurrencyConflict"
                )
            )
            {
                currentAdmin = await _adminRepository.GetByIdIgnoreFiltersAsync(
                    decryptedAdminId,
                    ct
                );
            }
            if (currentAdmin == null)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
            }

            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The administrator record was modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        if (txResult.IsFailure)
            return txResult;

        // Post-commit: Recalculate cached flags for both source and target tenants
        using (
            _rlsElevation?.Begin(
                RlsElevationReason.PlatformCrossTenant,
                "TransferAdminCommandHandler.RecalculateGuardianFlags"
            )
        )
        {
            await _guardianService.RecalculateLastSuperAdminFlags(oldTenantId, ct);
            if (targetTenant != null)
            {
                await _guardianService.RecalculateLastSuperAdminFlags(targetTenant.Id, ct);
            }
        }

        // Post-commit: Audit Log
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

        // Post-commit: Invalidate the admin's permission cache — their entire role set has changed
        _permissionCache.InvalidateAdmin(decryptedAdminId);

        return Result.Success();
    }
}
