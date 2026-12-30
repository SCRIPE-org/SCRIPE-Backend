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
    private readonly IUserRepository _userRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly IUserPermissionCache? _permissionCache;

    /// <summary>
    /// Initializes a new instance of the <see cref="RemoveMemberFromGroupCommandHandler"/> class.
    /// </summary>
    public RemoveMemberFromGroupCommandHandler(
        IUserGroupRepository repo,
        IUserRepository userRepository,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        IUserPermissionCache? permissionCache = null
    )
    {
        _repo = repo;
        _userRepository = userRepository;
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
        var userIdDecrypted = _idEncryption.TryDecrypt(request.UserId);

        if (
            groupIdDecrypted is null
            || groupIdDecrypted == Guid.Empty
            || userIdDecrypted is null
            || userIdDecrypted == Guid.Empty
        )
            return Error.Validation(ErrorCodes.InvalidId, "Invalid group or user ID");
        var groupId = groupIdDecrypted.Value;
        var userId = userIdDecrypted.Value;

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
            var memberUserIds = await _userRepository.GetExistingIdsIgnoreFiltersAsync(
                [userId],
                group.TenantId,
                ct
            );
            if (memberUserIds.Count == 0)
            {
                return Error.NotFound(
                    ErrorCodes.NotFound,
                    _l["entity.notFound", new { entity = _l.Entity("user") }]
                );
            }
        }

        if (
            !AccountScopePolicyHelper.IsSystemProtectedUser(_currentUser)
            && _currentUser.Id.HasValue
            && _currentUser.Id.Value == userId
        )
        {
            var groupDetails = await _repo.GetByIdWithDetailsAsync(groupId, ct);
            if (UserGroupSelfEvasionGuard.HasActiveRestrictions(groupDetails))
            {
                return AccountScopePolicyHelper.Forbidden(_l);
            }
        }

        var removed = await _repo.RemoveMemberAsync(groupId, userId, ct);
        if (!removed)
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["entity.notFound", new { entity = _l.Entity("userGroup") }]
            );

        _permissionCache?.InvalidateUser(userId);

        return Result.Success();
    }
}
