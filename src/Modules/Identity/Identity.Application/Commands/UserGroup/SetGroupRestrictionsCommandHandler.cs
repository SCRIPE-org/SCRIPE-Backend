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
// SET RESTRICTIONS
// ═══════════════════════════════════════════════════════════════

/// <summary>
/// Executes the business operations for processing the <see cref="SetGroupRestrictionsCommand"/>.
/// Integrates with ID parameter decryption checks, and localized response codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class SetGroupRestrictionsCommandHandler
    : IRequestHandler<SetGroupRestrictionsCommand, Result>
{
    private readonly IUserGroupRepository _repo;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly ICustomFieldRequiredFieldsQuery _requiredFields;
    private readonly IAdminPermissionCache? _permissionCache;

    /// <summary>
    /// Initializes a new instance of <see cref="SetGroupRestrictionsCommandHandler"/>.
    /// </summary>
    public SetGroupRestrictionsCommandHandler(
        IUserGroupRepository repo,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ILocalizer localizer,
        ICustomFieldRequiredFieldsQuery requiredFields,
        IAdminPermissionCache? permissionCache = null
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _l = localizer;
        _requiredFields = requiredFields;
        _permissionCache = permissionCache;
    }

    /// <summary>
    /// Replaces field-level restriction definitions for an existing user group.
    /// </summary>
    public async Task<Result> Handle(SetGroupRestrictionsCommand request, CancellationToken ct)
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

        if (!_currentUser.HasPermissionForTenant("user_groups.update", group.TenantId))
        {
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["entity.notFound", new { entity = _l.Entity("userGroup") }]
            );
        }

        var details = await _repo.GetByIdWithDetailsAsync(groupId, ct);
        if (
            !AccountScopePolicyHelper.IsSystemProtectedAdmin(_currentUser)
            && _currentUser.Id.HasValue
            && details?.AdminUserGroups.Any(m => m.AdminId == _currentUser.Id.Value) == true
        )
        {
            return AccountScopePolicyHelper.Forbidden(_l);
        }

        // Tier 1 field-level security, ruling R6, the GROUP-RESTRICTION half of the
        // guard -- same reasoning as AssignPermissionsToRoleCommandHandler's, and it
        // must sit on this path too: group restrictions UNION with role restrictions
        // (never override or reduce), so a required field left unguarded here is just
        // as reachable as leaving the role path unguarded. `PermissionCode` here may be
        // a bare resource or a dotted `resource.action` code -- the same
        // `Split('.')[0]` normalization the merge in AdminSecurityService already
        // applies is reproduced here so both shapes resolve to the same resource this
        // command's own persistence path stores against.
        foreach (var restriction in request.Restrictions)
        {
            if (restriction.RestrictedFields.Count == 0)
            {
                continue;
            }

            var resource = restriction.PermissionCode.Split('.')[0];
            var requiredKeys =
                await _requiredFields.GetRequiredFieldKeysAsync(resource, ct)
                ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var conflicting = restriction.RestrictedFields.Where(requiredKeys.Contains).ToList();
            if (conflicting.Count > 0)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l[
                        "fieldRestriction.requiredFieldCannotBeRestricted",
                        new { field = string.Join(", ", conflicting) }
                    ]
                );
            }
        }

        var restrictions = request.Restrictions.Select(
            r => new Identity.Domain.Entities.UserGroupRestriction
            {
                Id = Guid.NewGuid(),
                UserGroupId = groupId,
                PermissionCode = r.PermissionCode,
                RestrictedFieldsJson = System.Text.Json.JsonSerializer.Serialize(
                    r.RestrictedFields
                ),
            }
        );

        group.AdvanceRowVersion();
        try
        {
            await _repo.SetRestrictionsAsync(groupId, restrictions, ct);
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
