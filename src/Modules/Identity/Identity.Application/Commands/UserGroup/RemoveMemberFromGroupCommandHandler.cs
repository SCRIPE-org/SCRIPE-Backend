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
// REMOVE MEMBER
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Executes the business operations for processing the <see cref="RemoveMemberFromGroupCommand"/> command.
/// Integrates with ID parameter decryption checks to validate rules, update records, and persist changes.
/// </summary>
public sealed class RemoveMemberFromGroupCommandHandler
    : IRequestHandler<RemoveMemberFromGroupCommand, Result>
{
    private readonly IUserGroupRepository _repo;
    private readonly IAdminRepository _adminRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly IAdminPermissionCache? _permissionCache;

    /// <summary>
    /// Initializes a new instance of the <see cref="RemoveMemberFromGroupCommandHandler"/> class.
    /// </summary>
    public RemoveMemberFromGroupCommandHandler(
        IUserGroupRepository repo,
        IAdminRepository adminRepository,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        IAdminPermissionCache? permissionCache = null
    )
    {
        _repo = repo;
        _adminRepository = adminRepository;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _l = localizer;
        _permissionCache = permissionCache;
    }

    /// <summary>
    /// Handles the remove member from group operation.
    /// </summary>
    public async Task<Result> Handle(RemoveMemberFromGroupCommand request, CancellationToken ct)
    {
        var groupIdDecrypted = _idEncryption.TryDecrypt(request.GroupId);
        var adminIdDecrypted = _idEncryption.TryDecrypt(request.AdminId);

        if (
            groupIdDecrypted is null
            || groupIdDecrypted == Guid.Empty
            || adminIdDecrypted is null
            || adminIdDecrypted == Guid.Empty
        )
            return Error.Validation(ErrorCodes.InvalidId, "Invalid group or admin ID");
        var groupId = groupIdDecrypted.Value;
        var adminId = adminIdDecrypted.Value;

        var group = await _repo.GetByIdAsync(groupId, ct);
        if (group == null)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["entity.notFound", new { entity = _l.Entity("userGroup") }]
            );
        }

        if (!_currentUser.HasPermissionForTenant("user_groups.update", group.TenantId))
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["entity.notFound", new { entity = _l.Entity("userGroup") }]
            );
        }

        if (group.TenantId.HasValue)
        {
            var memberAdminIds = await _adminRepository.GetExistingIdsIgnoreFiltersAsync(
                [adminId],
                group.TenantId,
                ct
            );
            if (memberAdminIds.Count == 0)
            {
                return Error.NotFound(
                    ErrorCodes.NotFound,
                    _l["entity.notFound", new { entity = _l.Entity("admin") }]
                );
            }
        }

        if (
            !AccountScopePolicyHelper.IsSystemProtectedAdmin(_currentUser)
            && _currentUser.Id.HasValue
            && _currentUser.Id.Value == adminId
        )
        {
            var groupDetails = await _repo.GetByIdWithDetailsAsync(groupId, ct);
            if (UserGroupSelfEvasionGuard.HasActiveRestrictions(groupDetails))
            {
                return AccountScopePolicyHelper.Forbidden(_l);
            }
        }

        var removed = await _repo.RemoveMemberAsync(groupId, adminId, ct);
        if (!removed)
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["entity.notFound", new { entity = _l.Entity("userGroup") }]
            );

        _permissionCache?.InvalidateAdmin(adminId);

        return Result.Success();
    }
}
