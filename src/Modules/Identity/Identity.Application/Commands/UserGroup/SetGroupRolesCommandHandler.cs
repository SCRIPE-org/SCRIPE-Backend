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
// SET ROLES
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Executes the business operations for processing the <see cref="SetGroupRolesCommand"/>.
/// Integrates with ID parameter decryption checks, and localized response codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class SetGroupRolesCommandHandler : IRequestHandler<SetGroupRolesCommand, Result>
{
    private readonly IUserGroupRepository _repo;
    private readonly IRoleRepository _roleRepository;
    private readonly IAdminRepository _adminRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly IAdminPermissionCache? _permissionCache;

    /// <summary>
    /// Initializes a new instance of <see cref="SetGroupRolesCommandHandler"/>.
    /// </summary>
    public SetGroupRolesCommandHandler(
        IUserGroupRepository repo,
        IRoleRepository roleRepository,
        IAdminRepository adminRepository,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        IAdminPermissionCache? permissionCache = null
    )
    {
        _repo = repo;
        _roleRepository = roleRepository;
        _adminRepository = adminRepository;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _l = localizer;
        _permissionCache = permissionCache;
    }

    /// <summary>
    /// Replaces the role assignments for an existing user group.
    /// </summary>
    public async Task<Result> Handle(SetGroupRolesCommand request, CancellationToken ct)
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

        group.AdvanceRowVersion();
        try
        {
            await _repo.SetRolesAsync(groupId, roleIds, ct);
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
            var details = await _repo.GetByIdWithDetailsAsync(groupId, ct);
            if (details?.AdminUserGroups is { Count: > 0 })
            {
                foreach (var member in details.AdminUserGroups)
                    _permissionCache.InvalidateAdmin(member.AdminId);
            }
            else
            {
                _permissionCache.InvalidateAll();
            }
        }

        return Result.Success();
    }
}
