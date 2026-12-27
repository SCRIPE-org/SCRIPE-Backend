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
    private readonly IUserRepository? _userRepository;
    private readonly IUserPermissionCache? _permissionCache;
    private readonly IRoleRepository? _roleRepository;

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
        IUserRepository? userRepository = null,
        IUserPermissionCache? permissionCache = null,
        IRoleRepository? roleRepository = null
    )
    {
        _repo = repo;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _quotaService = quotaService;
        _l = localizer;
        _userRepository = userRepository;
        _permissionCache = permissionCache;
        _roleRepository = roleRepository;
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
            request.CascadeUsers
            && !AccountScopePolicyHelper.IsSystemProtectedUser(_currentUser)
            && !AccountScopePolicyHelper.HasPermissionForTenant(
                _currentUser,
                "users.delete",
                group.TenantId
            )
        )
        {
            return AccountScopePolicyHelper.Forbidden(_l);
        }

        var details = await _repo.GetByIdWithDetailsAsync(id, ct);
        if (UserGroupSelfEvasionGuard.IsSelfRestrictingGroup(details, _currentUser))
        {
            return AccountScopePolicyHelper.Forbidden(_l);
        }

        var affectedUserIds =
            details?.UserGroupMemberships.Select(m => m.UserId).Distinct().ToList() ?? [];

        if (
            request.CascadeUsers
            && !AccountScopePolicyHelper.IsSystemProtectedUser(_currentUser)
            && details != null
            && affectedUserIds.Count > 0
        )
        {
            var callerMinPriority = await RolePriorityPolicyHelper.ResolveCallerMinPriorityAsync(
                _currentUser,
                _userRepository,
                _roleRepository,
                ct,
                failClosedWhenCallerMissing: true
            );

            var cascadeCheck = await RolePriorityPolicyHelper.ValidateCascadeUsersAsync(
                details.UserGroupMemberships,
                callerMinPriority,
                _userRepository,
                _l,
                checkedUserIds: null,
                ct
            );
            if (cascadeCheck.IsFailure)
                return cascadeCheck.Error;
        }

        var count = await _repo.BulkDeleteAsync(new[] { id }, request.CascadeUsers, ct);

        if (count == 0)
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["entity.notFound", new { entity = _l.Entity("userGroup") }]
            );

        if (_permissionCache != null)
        {
            if (affectedUserIds.Count > 0)
            {
                foreach (var affectedId in affectedUserIds)
                    _permissionCache.InvalidateUser(affectedId);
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
