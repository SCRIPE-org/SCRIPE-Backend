using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.UserGroup;

// ═══════════════════════════════════════════════════════════════
// DELETE
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Executes the business operations for processing the <see cref="DeleteUserGroupCommand"/> command.
/// Integrates with ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class DeleteUserGroupCommandHandler : IRequestHandler<DeleteUserGroupCommand, Result>
{
    private readonly IUserGroupRepository _repo;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ITenantQuotaService _quotaService;
    private readonly ILocalizer _l;
    private readonly IAdminRepository? _adminRepository;
    private readonly IAdminPermissionCache? _permissionCache;

    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteUserGroupCommandHandler"/> class.
    /// </summary>
    public DeleteUserGroupCommandHandler(
        IUserGroupRepository repo,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ITenantQuotaService quotaService,
        ILocalizer localizer,
        IAdminRepository? adminRepository = null,
        IAdminPermissionCache? permissionCache = null
    )
    {
        _repo = repo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _quotaService = quotaService;
        _l = localizer;
        _adminRepository = adminRepository;
        _permissionCache = permissionCache;
    }

    /// <summary>
    /// Handles the delete user group operation.
    /// </summary>
    public async Task<Result> Handle(DeleteUserGroupCommand request, CancellationToken ct)
    {
        var idDecrypted = _idEncryption.TryDecrypt(request.Id);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
            return Error.Validation(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("userGroup") }]
            );
        var id = idDecrypted.Value;

        var group = await _repo.GetByIdAsync(id, ct);
        if (group == null)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["entity.notFound", new { entity = _l.Entity("userGroup") }]
            );
        }

        if (!_currentUser.HasPermissionForTenant("user_groups.delete", group.TenantId))
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["entity.notFound", new { entity = _l.Entity("userGroup") }]
            );
        }

        if (
            request.CascadeAdmins
            && !AccountScopePolicyHelper.IsSystemProtectedAdmin(_currentUser)
            && !AccountScopePolicyHelper.HasPermissionForTenant(
                _currentUser,
                "admins.delete",
                group.TenantId
            )
        )
        {
            return AccountScopePolicyHelper.Forbidden(_l);
        }

        var details = await _repo.GetByIdWithDetailsAsync(id, ct);
        var affectedAdminIds =
            details?.AdminUserGroups.Select(m => m.AdminId).Distinct().ToList() ?? [];

        if (
            request.CascadeAdmins
            && !AccountScopePolicyHelper.IsSystemProtectedAdmin(_currentUser)
            && details != null
        )
        {
            if (details.AdminUserGroups.Any(m => m.Admin != null && m.Admin.IsProtected))
            {
                return AccountScopePolicyHelper.Forbidden(_l);
            }

            if (_adminRepository != null && _currentUser.Id.HasValue)
            {
                var caller = await _adminRepository.GetWithRolesAsync(_currentUser.Id.Value, ct);
                var callerMinPriority =
                    caller
                        ?.AdminRoles.Where(ar => ar.IsActive && !ar.IsDeleted && ar.Role != null)
                        .Select(ar => ar.Role!.Priority)
                        .DefaultIfEmpty(int.MaxValue)
                        .Min()
                    ?? int.MaxValue;

                foreach (var memberId in affectedAdminIds)
                {
                    var memberWithRoles = await _adminRepository.GetWithRolesAsync(memberId, ct);
                    var memberBestPriority =
                        memberWithRoles
                            ?.AdminRoles.Where(ar =>
                                ar.IsActive && !ar.IsDeleted && ar.Role != null
                            )
                            .Select(ar => ar.Role!.Priority)
                            .DefaultIfEmpty(int.MaxValue)
                            .Min()
                        ?? int.MaxValue;
                    if (memberBestPriority <= callerMinPriority)
                    {
                        return AccountScopePolicyHelper.Forbidden(
                            _l,
                            ErrorCodes.RoleInsufficientPriority,
                            "role.insufficientPriority"
                        );
                    }
                }
            }
        }

        var count = await _repo.BulkDeleteAsync(new[] { id }, request.CascadeAdmins, ct);

        if (count == 0)
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["entity.notFound", new { entity = _l.Entity("userGroup") }]
            );

        if (_permissionCache != null)
        {
            if (affectedAdminIds.Count > 0)
            {
                foreach (var affectedId in affectedAdminIds)
                    _permissionCache.InvalidateAdmin(affectedId);
            }
            else
            {
                _permissionCache.InvalidateAll();
            }
        }

        // Notify quota counter system of the deleted user group
        if (group.TenantId.HasValue)
            await _quotaService.OnResourceDeletedAsync(group.TenantId.Value, "usergroup", ct);

        return Result.Success();
    }
}
