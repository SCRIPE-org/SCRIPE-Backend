using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Events;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace Identity.Application.Commands.Admin;

/// <summary>
/// Handler for remove role from admin command
/// </summary>
public sealed class RemoveRoleFromAdminCommandHandler
    : IRequestHandler<RemoveRoleFromAdminCommand, Result<bool>>
{
    private readonly IAdminRepository _adminRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IDataScopeService _dataScopeService;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IRoleAuditService _auditService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly ILocalizer _l;
    private readonly INavigationCacheStampService? _navCacheStampService;
    private readonly ILogger<RemoveRoleFromAdminCommandHandler>? _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="RemoveRoleFromAdminCommandHandler"/> class.
    /// </summary>
    public RemoveRoleFromAdminCommandHandler(
        IAdminRepository adminRepository,
        IRoleRepository roleRepository,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IDataScopeService dataScopeService,
        IIdentityUnitOfWork unitOfWork,
        IRoleAuditService auditService,
        IAdminPermissionCache permissionCache,
        ILocalizer localizer,
        INavigationCacheStampService? navCacheStampService = null,
        ILogger<RemoveRoleFromAdminCommandHandler>? logger = null
    )
    {
        _adminRepository = adminRepository;
        _roleRepository = roleRepository;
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
    /// Handles the remove role from admin operation.
    /// </summary>
    public async Task<Result<bool>> Handle(RemoveRoleFromAdminCommand request, CancellationToken ct)
    {
        var adminId = _idEncryption.TryDecrypt(request.AdminId);
        var roleId = _idEncryption.TryDecrypt(request.RoleId);
        Guid? tenantId = null;
        if (!string.IsNullOrEmpty(request.TenantId))
        {
            var decryptedTenantId = _idEncryption.TryDecrypt(request.TenantId);
            if (!decryptedTenantId.HasValue || decryptedTenantId.Value == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
                );
            }

            tenantId = decryptedTenantId.Value;
        }

        if (!adminId.HasValue || !roleId.HasValue)
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("admin") }]
            );

        var admin = await _adminRepository.GetWithRolesAsync(adminId.Value, ct);
        if (admin == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));

        // GetWithRolesAsync uses IgnoreQueryFilters — without this check, any admin holding the
        // ordinary admins.assign_roles permission could remove another tenant's admin's role
        // assignment. Mirrors TransferAdminCommandHandler's "Security: Prevent accessing admins
        // from other tenants" check. See SCRIPE_System_Recovery_Master_Ledger.md NEW-P0-6.
        if (_currentUser.TenantId.HasValue)
        {
            if (admin.TenantId != _currentUser.TenantId)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
            }
        }
        else if (!_currentUser.IsSystemProtectedAdmin)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("admin"));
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

        var assignment = admin.AdminRoles.FirstOrDefault(ar =>
            ar.RoleId == roleId.Value && ar.TenantId == tenantId
        );
        if (assignment == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("roleAssignment"));

        if (admin.IsProtected && !_currentUser.IsSystemProtectedAdmin)
            return AccountScopePolicyHelper.Forbidden(_l);

        // Last SuperAdmin protection & caller privilege validation
        var role = await _roleRepository.GetByIdAsync(roleId.Value, ct)
            ?? await _roleRepository.GetByIdIgnoringFiltersAsync(roleId.Value, ct);
        if (role != null)
        {
            var guardResult = await RoleAssignabilityGuard.ValidateAgainstCallerPrivilegeAsync(
                _roleRepository,
                _adminRepository,
                _currentUser,
                [role],
                _l,
                ct
            );
            if (guardResult.IsFailure)
            {
                return guardResult.Error;
            }
        }

        if (role != null && role.Code.EndsWith("_SUPER_ADMIN", StringComparison.OrdinalIgnoreCase))
        {
            // Count other admins with this role (excluding current admin being modified)
            var roleAdminCount = await _roleRepository.CountAdminsWithRoleAsync(roleId.Value, ct);

            // If only 1 admin has this role and we're removing it, block
            if (roleAdminCount <= 1)
            {
                return Error.Validation(
                    ErrorCodes.RoleSystemProtected,
                    _l["role.cannotDeleteSystem"]
                );
            }
        }

        admin.AdminRoles.Remove(assignment);
        await _unitOfWork.SaveChangesAsync(ct);

        // Audit log the role removal
        await _auditService.LogRoleRemovalAsync(
            new RoleRemovalAuditEvent(
                AdminId: adminId.Value,
                RoleId: roleId.Value,
                TenantId: tenantId,
                RemovedBy: _currentUser.Id,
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
