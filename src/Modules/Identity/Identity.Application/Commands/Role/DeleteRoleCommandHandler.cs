using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Handler for DeleteRoleCommand
/// Supports admin transfer to fallback role before deletion
/// </summary>
public sealed class DeleteRoleCommandHandler : IRequestHandler<DeleteRoleCommand, Result>
{
    private readonly IRoleRepository _roleRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;
    private readonly ITenantGuardianService _guardianService;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly ITenantQuotaService _quotaService;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;

    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteRoleCommandHandler"/> class.
    /// </summary>
    public DeleteRoleCommandHandler(
        IRoleRepository roleRepository,
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption,
        IIdentityUnitOfWork unitOfWork,
        IDataScopeService dataScopeService,
        ITenantGuardianService guardianService,
        IAdminPermissionCache permissionCache,
        ITenantQuotaService quotaService,
        ILocalizer localizer,
        ICurrentUser currentUser
    )
    {
        _roleRepository = roleRepository;
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
        _guardianService = guardianService;
        _permissionCache = permissionCache;
        _quotaService = quotaService;
        _l = localizer;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Handles the delete role operation.
    /// </summary>
    public async Task<Result> Handle(DeleteRoleCommand request, CancellationToken ct)
    {
        var idDecrypted = _idEncryption.TryDecrypt(request.Id);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("role") }]
            );
        }
        var id = idDecrypted.Value;

        var role = await _roleRepository.GetByIdAsync(id, ct);
        if (role == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));
        }

        if (!_currentUser.HasPermissionForTenant("roles.delete", role.TenantId))
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));

        if (role.IsSystem)
        {
            return Error.Validation(ErrorCodes.RoleSystemProtected, _l["role.cannotDeleteSystem"]);
        }

        // Guardian validation: block deletion of protected roles (super admin, default)
        var guardianResult = await _guardianService.ValidateRoleDeletion(id, ct);
        if (guardianResult.IsFailure)
        {
            return guardianResult;
        }

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "roles.delete",
            ct
        );
        if (accessibleTenantIds != null)
        {
            if (!role.TenantId.HasValue)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));
            }

            if (!accessibleTenantIds.Contains(role.TenantId.Value))
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));
            }
        }

        // Check if role has admins
        var adminCount = await _roleRepository.CountAdminsWithRoleAsync(id, ct);
        if (adminCount > 0)
        {
            if (string.IsNullOrEmpty(request.FallbackRoleId))
            {
                // Return warning with admin count
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["role.cannotDeleteWithAdmins", new { count = adminCount }]
                );
            }

            // Validate fallback role
            var fallbackIdDecrypted = _idEncryption.TryDecrypt(request.FallbackRoleId);
            if (fallbackIdDecrypted is null || fallbackIdDecrypted == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = _l.Entity("role") }]
                );
            }
            var fallbackId = fallbackIdDecrypted.Value;

            var fallbackRole = await _roleRepository.GetByIdAsync(fallbackId, ct);
            if (fallbackRole == null)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("role"));
            }

            // Ensure fallback role is in same tenant
            if (role.TenantId != fallbackRole.TenantId)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["role.fallbackMustBeSameTenant"]
                );
            }

            // Transfer admins to fallback role via repository
            await _adminRepository.TransferAdminsFromRoleToRoleAsync(id, fallbackId, ct);
        }

        _roleRepository.Delete(role);
        await _unitOfWork.SaveChangesAsync(ct);

        // Invalidate cache for all admins who had this role
        _permissionCache.InvalidateByRole(id);

        // Notify quota counter system of the deleted role
        if (role.TenantId.HasValue)
            await _quotaService.OnResourceDeletedAsync(role.TenantId.Value, "role", ct);

        return Result.Success();
    }
}
