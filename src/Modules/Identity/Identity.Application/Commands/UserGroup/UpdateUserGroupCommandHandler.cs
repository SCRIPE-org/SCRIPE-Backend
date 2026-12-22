using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Commands;
using Identity.Application.Services;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.UserGroup;

// ═══════════════════════════════════════════════════════════════
// UPDATE
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Command handler that coordinates updates to existing User Group definitions.
///
/// Process Flow:
/// 1. Decrypts the incoming group identifier using <see cref="IIdEncryptionService"/>.
/// 2. Validates existence of the group record from the repository, returning a localized not-found error if missing.
/// 3. Updates multi-lingual metadata columns (names and descriptions in English and Arabic) and status options.
/// 4. Synchronizes group-role associations if roles are included in the request request body.
/// 5. Commits all database updates atomically using the identity unit of work unit pattern.
/// </summary>
public sealed class UpdateUserGroupCommandHandler : IRequestHandler<UpdateUserGroupCommand, Result>
{
    private readonly IUserGroupRepository _repo;
    private readonly IRoleRepository _roleRepository;
    private readonly IUserRepository _adminRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly IAdminPermissionCache? _permissionCache;

    /// <summary>
    /// Initializes a new instance of <see cref="UpdateUserGroupCommandHandler"/>.
    /// </summary>
    public UpdateUserGroupCommandHandler(
        IUserGroupRepository repo,
        IRoleRepository roleRepository,
        IUserRepository adminRepository,
        IIdentityUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        IAdminPermissionCache? permissionCache = null
    )
    {
        _repo = repo;
        _roleRepository = roleRepository;
        _adminRepository = adminRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _l = localizer;
        _permissionCache = permissionCache;
    }

    /// <summary>
    /// Updates bilingual metadata, status, and assigned roles for an existing user group.
    /// </summary>
    public async Task<Result> Handle(UpdateUserGroupCommand request, CancellationToken ct)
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
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["entity.notFound", new { entity = _l.Entity("userGroup") }]
            );

        if (!_currentUser.HasPermissionForTenant("user_groups.update", group.TenantId))
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["entity.notFound", new { entity = _l.Entity("userGroup") }]
            );
        }

        if (
            request.RowVersion is { Length: > 0 }
            && group.RowVersion is { Length: > 0 }
            && !group.RowVersion.SequenceEqual(request.RowVersion)
        )
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The user group record was modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        if (
            !request.IsActive
            && !AccountScopePolicyHelper.IsSystemProtectedAdmin(_currentUser)
            && _currentUser.Id is Guid callerId
            && callerId != Guid.Empty
        )
        {
            var details = await _repo.GetByIdWithDetailsAsync(id, ct);
            if (UserGroupSelfEvasionGuard.IsSelfRestrictingGroup(details, _currentUser))
                return AccountScopePolicyHelper.Forbidden(_l);
        }

        // Process roles
        List<Guid>? resolvedRoleIds = null;
        if (request.RoleIds != null)
        {
            if (
                !EncryptedIdListResolver.TryResolveAll(
                    request.RoleIds,
                    _idEncryption,
                    out var roleIds
                )
            )
            {
                return Error.Validation(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = _l.Entity("role") }]
                );
            }

            var roleValidation = await RoleAssignabilityGuard.ValidateRoleIdsAsync(
                _roleRepository,
                _adminRepository,
                _currentUser,
                roleIds,
                group.TenantId,
                _l,
                ct
            );
            if (roleValidation.IsFailure)
                return roleValidation.Error;

            resolvedRoleIds = roleIds;
        }

        group.NameEn = request.NameEn;
        group.NameAr = request.NameAr;
        group.DescriptionEn = request.DescriptionEn;
        group.DescriptionAr = request.DescriptionAr;
        group.IsActive = request.IsActive;

        try
        {
            await _unitOfWork.ExecuteInTransactionAsync(
                async txCt =>
                {
                    _repo.Update(group);
                    group.AdvanceRowVersion();
                    if (resolvedRoleIds != null)
                    {
                        await _repo.SetRolesAsync(group.Id, resolvedRoleIds, txCt);
                    }

                    await _unitOfWork.SaveChangesAsync(txCt);
                },
                ct
            );
        }
        catch (Exception ex) when (ex.GetType().Name == "DbUpdateConcurrencyException")
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The user group record was modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        if (_permissionCache != null)
        {
            var details = await _repo.GetByIdWithDetailsAsync(group.Id, ct);
            if (details?.UserGroupMemberships is { Count: > 0 })
            {
                foreach (var member in details.UserGroupMemberships)
                {
                    _permissionCache.InvalidateAdmin(member.UserId);
                }
            }
            else
            {
                _permissionCache.InvalidateAll();
            }
        }

        return Result.Success();
    }
}
