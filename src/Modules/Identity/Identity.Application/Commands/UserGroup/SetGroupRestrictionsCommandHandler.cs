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
    private readonly IPermissionRepository? _permissionRepository;

    /// <summary>
    /// Initializes a new instance of <see cref="SetGroupRestrictionsCommandHandler"/>.
    /// </summary>
    public SetGroupRestrictionsCommandHandler(
        IUserGroupRepository repo,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        ILocalizer localizer,
        ICustomFieldRequiredFieldsQuery requiredFields,
        IAdminPermissionCache? permissionCache = null,
        IPermissionRepository? permissionRepository = null
    )
    {
        _repo = repo;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _l = localizer;
        _requiredFields = requiredFields;
        _permissionCache = permissionCache;
        _permissionRepository = permissionRepository;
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

        var details = await _repo.GetByIdWithDetailsAsync(groupId, ct);
        var selfMutationGuard = UserGroupSelfEvasionGuard.EnsureCallerCannotMutateOwnRestrictions(
            details,
            _currentUser,
            _l
        );
        if (selfMutationGuard.IsFailure)
            return selfMutationGuard.Error;

        var normalizedEntries = new List<(string PermissionCode, List<string> RestrictedFields)>(
            request.Restrictions.Count
        );
        foreach (var restriction in request.Restrictions)
        {
            if (string.IsNullOrWhiteSpace(restriction.PermissionCode))
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["validation.required", new { field = "PermissionCode" }]
                );
            }

            var normalizedFields = (restriction.RestrictedFields ?? [])
                .Where(static f => !string.IsNullOrWhiteSpace(f))
                .Select(static f => f.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (normalizedFields.Count == 0)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["validation.listEmpty", new { field = "RestrictedFields" }]
                );
            }

            normalizedEntries.Add((restriction.PermissionCode.Trim(), normalizedFields));
        }

        // Tier 1 field-level security, ruling R6, the GROUP-RESTRICTION half of the
        // guard -- same reasoning as AssignPermissionsToRoleCommandHandler's, and it
        // must sit on this path too: group restrictions UNION with role restrictions
        // (never override or reduce), so a required field left unguarded here is just
        // as reachable as leaving the role path unguarded. `PermissionCode` may be a
        // bare resource (single or multi-segment, e.g. `crm.opportunities`) or a full
        // dotted `resource.action` code; resolve via PermissionResourceNormalizer so
        // dotted resources are never truncated at the first segment.
        Dictionary<string, string>? codeToResource = null;
        HashSet<string>? knownResources = null;
        if (_permissionRepository is not null && normalizedEntries.Count > 0)
        {
            var catalog = (await _permissionRepository.GetFilteredAsync(null, null, ct)) ?? [];
            if (catalog.Count > 0)
            {
                codeToResource = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                knownResources = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var perm in catalog)
                {
                    if (perm is null || string.IsNullOrWhiteSpace(perm.Resource))
                        continue;
                    var normalizedResource = perm.Resource.Trim().ToLowerInvariant();
                    knownResources.Add(normalizedResource);
                    codeToResource[perm.PermissionCode] = normalizedResource;
                }
            }
        }

        foreach (var (permissionCode, restrictedFields) in normalizedEntries)
        {
            var resource = PermissionResourceNormalizer.ExtractResource(
                permissionCode,
                codeToResource,
                knownResources
            );
            var requiredKeys =
                await _requiredFields.GetRequiredFieldKeysAsync(resource, ct)
                ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var conflicting = restrictedFields.Where(requiredKeys.Contains).ToList();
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

        var restrictions = normalizedEntries.Select(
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
