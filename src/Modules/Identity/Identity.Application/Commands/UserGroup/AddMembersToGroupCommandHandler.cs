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
    private readonly IAdminRepository _adminRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly IRoleRepository? _roleRepository;
    private readonly IAdminPermissionCache? _permissionCache;

    /// <summary>
    /// Initializes a new instance of the <see cref="AddMembersToGroupCommandHandler"/> class.
    /// </summary>
    public AddMembersToGroupCommandHandler(
        IUserGroupRepository repo,
        IAdminRepository adminRepository,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        IRoleRepository? roleRepository = null,
        IAdminPermissionCache? permissionCache = null
    )
    {
        _repo = repo;
        _adminRepository = adminRepository;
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
                request.AdminIds,
                _idEncryption,
                out var distinctAdminIds
            )
        )
        {
            return Error.Validation(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("admin") }]
            );
        }

        if (distinctAdminIds.Count == 0)
            return Error.Validation(ErrorCodes.ValidationFailed, "No valid admin IDs provided");

        if (
            !AccountScopePolicyHelper.IsSystemProtectedAdmin(_currentUser)
            && _currentUser.Id.HasValue
            && _currentUser.Id.Value != Guid.Empty
            && distinctAdminIds.Contains(_currentUser.Id.Value)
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
                    _adminRepository,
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

        var existingAdminIds = await _adminRepository.GetExistingIdsIgnoreFiltersAsync(
            distinctAdminIds,
            group.TenantId,
            ct
        );
        if (existingAdminIds.Count != distinctAdminIds.Count)
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["entity.notFound", new { entity = _l.Entity("admin") }]
            );
        }

        await _repo.AddMembersAsync(groupId, distinctAdminIds, ct);

        if (_permissionCache != null)
        {
            foreach (var addedAdminId in distinctAdminIds)
            {
                _permissionCache.InvalidateAdmin(addedAdminId);
            }
        }

        return Result.Success();
    }
}
