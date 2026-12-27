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
// ADD MEMBERS
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Executes the business operations for processing the <see cref="AddMembersToGroupCommand"/> command.
/// Integrates with ID parameter decryption checks, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class AddMembersToGroupCommandHandler
    : IRequestHandler<AddMembersToGroupCommand, Result>
{
    private readonly IUserGroupRepository _repo;
    private readonly IUserRepository _userRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly IRoleRepository? _roleRepository;
    private readonly IUserPermissionCache? _permissionCache;

    /// <summary>
    /// Initializes a new instance of the <see cref="AddMembersToGroupCommandHandler"/> class.
    /// </summary>
    public AddMembersToGroupCommandHandler(
        IUserGroupRepository repo,
        IUserRepository userRepository,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        IRoleRepository? roleRepository = null,
        IUserPermissionCache? permissionCache = null
    )
    {
        _repo = repo;
        _userRepository = userRepository;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _l = localizer;
        _roleRepository = roleRepository;
        _permissionCache = permissionCache;
    }

    /// <summary>
    /// Handles the add members to group operation.
    /// </summary>
    public async Task<Result> Handle(AddMembersToGroupCommand request, CancellationToken ct)
    {
        var groupIdDecrypted = _idEncryption.TryDecrypt(request.GroupId);
        if (groupIdDecrypted is null || groupIdDecrypted == Guid.Empty)
            return Error.Validation(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("userGroup") }]
            );
        var groupId = groupIdDecrypted.Value;

        var group = await _repo.GetByIdAsync(groupId, ct);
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
            !EncryptedIdListResolver.TryResolveAll(
                request.UserIds,
                _idEncryption,
                out var distinctUserIds
            )
        )
        {
            return Error.Validation(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("user") }]
            );
        }

        if (distinctUserIds.Count == 0)
            return Error.Validation(ErrorCodes.ValidationFailed, "No valid user IDs provided");

        if (
            !AccountScopePolicyHelper.IsSystemProtectedUser(_currentUser)
            && _currentUser.Id.HasValue
            && _currentUser.Id.Value != Guid.Empty
            && distinctUserIds.Contains(_currentUser.Id.Value)
        )
        {
            return AccountScopePolicyHelper.Forbidden(_l);
        }

        if (_roleRepository != null)
        {
            var groupDetails = await _repo.GetByIdWithDetailsAsync(groupId, ct);
            if (groupDetails != null)
            {
                var guardResult = await RoleAssignabilityGuard.ValidateUserGroupIdsAsync(
                    _repo,
                    _roleRepository,
                    _userRepository,
                    _currentUser,
                    [groupId],
                    group.TenantId,
                    _l,
                    ct
                );
                if (guardResult.IsFailure)
                {
                    return guardResult.Error;
                }
            }
        }

        var existingUserIds = await _userRepository.GetExistingIdsIgnoreFiltersAsync(
            distinctUserIds,
            group.TenantId,
            ct
        );
        if (existingUserIds.Count != distinctUserIds.Count)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["entity.notFound", new { entity = _l.Entity("user") }]
            );
        }

        await _repo.AddMembersAsync(groupId, distinctUserIds, ct);

        if (_permissionCache != null)
        {
            foreach (var addedUserId in distinctUserIds)
            {
                _permissionCache.InvalidateUser(addedUserId);
            }
        }

        return Result.Success();
    }
}
