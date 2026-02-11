using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Handler for DeleteRoleCommand
/// Supports admin transfer to fallback role before deletion
/// </summary>
public sealed class DeleteRoleCommandHandler : ICommandHandler<DeleteRoleCommand>
{
    private readonly IRoleRepository _roleRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;
    private readonly ITenantGuardianService _guardianService;
    private readonly IAdminPermissionCache _permissionCache;

    public DeleteRoleCommandHandler(
        IRoleRepository roleRepository,
        IAdminRepository adminRepository,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork,
        IDataScopeService dataScopeService,
        ITenantGuardianService guardianService,
        IAdminPermissionCache permissionCache
    )
    {
        _roleRepository = roleRepository;
        _adminRepository = adminRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _dataScopeService = dataScopeService;
        _guardianService = guardianService;
        _permissionCache = permissionCache;
    }

    public async Task<Result> Handle(DeleteRoleCommand request, CancellationToken ct)
    {
        var id = _idEncryption.Decrypt(request.Id);
        if (id == Guid.Empty)
        {
            return Error.NotFound("Invalid role ID");
        }

        var role = await _roleRepository.GetByIdAsync(id, ct);
        if (role == null)
        {
            return Error.NotFound("Role not found");
        }

        if (role.IsSystem)
        {
            return Error.Validation("Cannot delete system roles");
        }

        // Guardian validation: block deletion of protected roles (super admin, default)
        var guardianResult = await _guardianService.ValidateRoleDeletion(id, ct);
        if (guardianResult.IsFailure)
        {
            return guardianResult;
        }

        // Validate Data Scope
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("roles.delete", ct);
        if (accessibleTenantIds != null)
        {
            if (!role.TenantId.HasValue)
            {
                return Error.NotFound("Role not found");
            }

            if (!accessibleTenantIds.Contains(role.TenantId.Value))
            {
                return Error.NotFound("Role not found");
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
                    $"Cannot delete role with {adminCount} assigned admin(s). Provide a FallbackRoleId to transfer admins before deletion."
                );
            }

            // Validate fallback role
            var fallbackId = _idEncryption.Decrypt(request.FallbackRoleId);
            if (fallbackId == Guid.Empty)
            {
                return Error.NotFound("Invalid fallback role ID");
            }

            var fallbackRole = await _roleRepository.GetByIdAsync(fallbackId, ct);
            if (fallbackRole == null)
            {
                return Error.NotFound("Fallback role not found");
            }

            // Ensure fallback role is in same tenant
            if (role.TenantId != fallbackRole.TenantId)
            {
                return Error.Validation("Fallback role must be in the same tenant");
            }

            // Transfer admins to fallback role via repository
            await _adminRepository.TransferAdminsFromRoleToRoleAsync(id, fallbackId, ct);
        }

        _roleRepository.Delete(role);
        await _unitOfWork.SaveChangesAsync(ct);

        // Invalidate cache for all admins who had this role
        _permissionCache.InvalidateByRole(id);

        return Result.Success();
    }
}
