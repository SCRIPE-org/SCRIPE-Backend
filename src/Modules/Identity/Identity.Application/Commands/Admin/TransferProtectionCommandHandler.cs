using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Handler for TransferProtectionCommand.
/// Transfers the IsProtected flag from the current protected admin to the target admin.
/// Automatically assigns the Tenant Super Admin role to the target admin to prevent Guardian Rule A-003 violations.
/// </summary>
public sealed class TransferProtectionCommandHandler
    : IRequestHandler<TransferProtectionCommand, Result>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly ITenantGuardianService _guardianService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="TransferProtectionCommandHandler"/> class.
    /// </summary>
    public TransferProtectionCommandHandler(
        IAdminRepository adminRepository,
        IRoleRepository roleRepository,
        ITenantGuardianService guardianService,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IAdminPermissionCache permissionCache,
        ILocalizer localizer
    )
    {
        _adminRepository = adminRepository;
        _roleRepository = roleRepository;
        _guardianService = guardianService;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _permissionCache = permissionCache;
        _l = localizer;
    }

    /// <summary>
    /// Handles the transfer protection operation.
    /// </summary>
    public async Task<Result> Handle(TransferProtectionCommand request, CancellationToken ct)
    {
        // Decrypt ID
        var toIdDecrypted = _idEncryption.TryDecrypt(request.ToAdminId);

        if (toIdDecrypted is null || toIdDecrypted == Guid.Empty)
            return Error.Validation(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("admin") }]
            );
        var toId = toIdDecrypted.Value;

        // Load target admin
        var toAdmin = await _adminRepository.GetByIdIgnoreFiltersAsync(toId, ct);
        if (toAdmin == null || toAdmin.IsDeleted || !toAdmin.IsActive)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        // GetByIdIgnoreFiltersAsync bypasses the tenant filter — without this check, any admin
        // holding the ordinary admins.update permission could make an arbitrary admin in an
        // arbitrary OTHER tenant the new protected guardian of that tenant. Mirrors
        // TransferAdminCommandHandler's "Security: Prevent accessing admins from other tenants"
        // check. See SCRIPE_System_Recovery_Master_Ledger.md NEW-P0-8.
        if (_currentUser.TenantId.HasValue)
        {
            if (toAdmin.TenantId != _currentUser.TenantId)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
            }
        }
        else if (!_currentUser.IsSystemProtectedAdmin)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
        }

        // Load the currently protected admin for this tenant scope
        var fromAdmin = await _adminRepository.GetProtectedAdminAsync(toAdmin.TenantId, ct);

        if (fromAdmin == null)
            return Error.NotFound(ErrorCodes.NotFound, _l["admin.noProtectedAdminFound"]);

        var isOwnerOrProtected =
            _currentUser.IsSystemProtectedAdmin
            || (_currentUser.Id.HasValue && _currentUser.Id.Value == fromAdmin.Id);
        var hasAssignRoles =
            _currentUser.IsSystemProtectedAdmin
            || _currentUser.HasPermissionForTenant("admins.assign_roles", toAdmin.TenantId);
        if (!isOwnerOrProtected || !hasAssignRoles)
            return AccountScopePolicyHelper.Forbidden(_l);

        if (fromAdmin.Id == toAdmin.Id)
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["validation.invalidValue", new { field = _l.Entity("admin") }]
            );

        // Target must not already be protected
        if (toAdmin.IsProtected)
            return Error.Validation(
                ErrorCodes.AlreadyExists,
                _l["entity.alreadyExists", new { entity = _l.Entity("admin") }]
            );

        // Find the Tenant Super Admin role for this scope
        var superAdminRole = await _roleRepository.GetTenantSuperAdminRoleAsync(
            toAdmin.TenantId,
            ct
        );
        if (superAdminRole == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));

        if (superAdminRole.Code == "SYSTEM_SUPER_ADMIN" && !_currentUser.IsSystemProtectedAdmin)
        {
            return AccountScopePolicyHelper.Forbidden(
                _l,
                ErrorCodes.Forbidden,
                "role.protectedRoleExclusive"
            );
        }

        // Execute in retriable transaction
        var txResult = await _unitOfWork.ExecuteInTransactionAsync<Result>(
            async (cancellationToken) =>
            {
                // 1. Perform the transfer
                fromAdmin.IsProtected = false;
                toAdmin.IsProtected = true;

                _adminRepository.Update(fromAdmin);
                _adminRepository.Update(toAdmin);

                // 2. Assign Tenant Super Admin role to the new admin (if they don't already have it)
                // We use AddRoleDirectAsync to bypass entity tracking complexities during transfer
                var currentRoleIds = await _adminRepository.GetRoleIdsForAdminAsync(
                    toAdmin.Id,
                    cancellationToken
                );
                if (!currentRoleIds.Contains(superAdminRole.Id))
                {
                    await _adminRepository.AddRoleDirectAsync(
                        toAdmin.Id,
                        superAdminRole.Id,
                        toAdmin.TenantId,
                        cancellationToken
                    );
                }

                return Result.Success();
            },
            ct
        );

        if (txResult.IsFailure)
            return txResult;

        _permissionCache.InvalidateAdmin(fromAdmin.Id);
        _permissionCache.InvalidateAdmin(toAdmin.Id);

        // 3. Recalculate Guardian Flags (must be done after commit)
        await _guardianService.RecalculateLastSuperAdminFlags(toAdmin.TenantId, ct);

        return Result.Success();
    }
}
