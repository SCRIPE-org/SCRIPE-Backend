using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Role;
using Identity.Domain.Interfaces;

namespace Identity.Application.Services;

/// <summary>
/// Shared fail-closed validation, normalization, escalation, tenant-entitlement, and required-field
/// guard helper for role permission assignments across <c>AssignPermissionsToRole</c> and <c>CreateRole</c>.
/// </summary>
internal static partial class RolePermissionAssignmentValidator
{
    internal static async Task<
        Result<(
            List<(Guid PermissionId, string? Scope, List<string>? Restrictions, string? RecordScope)> Assignments,
            HashSet<string> PermissionCodes
        )>
    > ValidateAndResolveAsync(
        Guid? targetTenantId,
        IReadOnlyList<PermissionAssignment>? assignments,
        IReadOnlyList<string>? rawPermissionIds,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IPermissionRepository permissionRepository,
        ITenantPermissionRepository tenantPermissionRepository,
        ICustomFieldRequiredFieldsQuery requiredFields,
        ILocalizer localizer,
        CancellationToken ct
    )
    {
        var userPermissionCodes = currentUser.Permissions.ToHashSet(
            StringComparer.OrdinalIgnoreCase
        );

        var requestedAssignments =
            new List<(Guid PermissionId, string? Scope, List<string>? Restrictions, string? RecordScope)>();
        var seenPermissionIds = new HashSet<Guid>();

        if (assignments is not null)
        {
            foreach (var assignment in assignments)
            {
                if (
                    assignment is null
                    || !TryResolveGuid(assignment.PermissionId, idEncryption, out var permissionId)
                )
                {
                    return Error.Validation(
                        ErrorCodes.InvalidId,
                        localizer[
                            "entity.invalidId",
                            new { entity = localizer.Entity("permission") }
                        ]
                    );
                }

                if (!seenPermissionIds.Add(permissionId))
                    continue;

                requestedAssignments.Add(
                    (
                        permissionId,
                        assignment.ScopeOverride,
                        NormalizeRestrictedFields(assignment.RestrictedFields),
                        string.IsNullOrWhiteSpace(assignment.RecordScope)
                            ? null
                            : assignment.RecordScope.Trim().ToLowerInvariant()
                    )
                );
            }
        }

        if (rawPermissionIds is not null)
        {
            foreach (var rawId in rawPermissionIds)
            {
                if (!TryResolveGuid(rawId, idEncryption, out var permissionId))
                {
                    return Error.Validation(
                        ErrorCodes.InvalidId,
                        localizer[
                            "entity.invalidId",
                            new { entity = localizer.Entity("permission") }
                        ]
                    );
                }

                if (!seenPermissionIds.Add(permissionId))
                    continue;

                requestedAssignments.Add((permissionId, null, null, null));
            }
        }

        if (requestedAssignments.Count == 0)
        {
            return (
                new List<(Guid PermissionId, string? Scope, List<string>? Restrictions, string? RecordScope)>(),
                new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            );
        }

        var permissionsById = (
            await permissionRepository.GetByIdsAsync(seenPermissionIds, ct)
        ).ToDictionary(permission => permission.Id);

        HashSet<Guid>? tenantAllowedPermissionIds = null;
        if (targetTenantId.HasValue)
        {
            var tenantPermIds = await tenantPermissionRepository.GetPermissionIdsForTenantAsync(
                targetTenantId.Value,
                ct
            );
            tenantAllowedPermissionIds = tenantPermIds.ToHashSet();
        }

        var validAssignments =
            new List<(Guid PermissionId, string? Scope, List<string>? Restrictions, string? RecordScope)>();
        foreach (var (permissionId, scope, restrictions, recordScope) in requestedAssignments)
        {
            if (!permissionsById.TryGetValue(permissionId, out var permission))
            {
                return Error.NotFound(ErrorCodes.NotFound, localizer.NotFound("permission"));
            }

            var permissionCode = $"{permission.Resource}.{permission.Action}";
            if (!userPermissionCodes.Contains(permissionCode))
            {
                return Error.Forbidden(
                    ErrorCodes.PermissionEscalation,
                    localizer["role.permissionEscalation", new { permission = permissionCode }]
                );
            }

            if (permission.PlatformOnly && targetTenantId.HasValue)
            {
                return Error.Forbidden(
                    ErrorCodes.PermissionEscalation,
                    localizer[
                        "role.platformOnlyPermissionOnTenantRole",
                        new { permission = permissionCode }
                    ]
                );
            }

            if (
                targetTenantId.HasValue
                && tenantAllowedPermissionIds != null
                && !tenantAllowedPermissionIds.Contains(permissionId)
            )
            {
                return Error.Forbidden(
                    ErrorCodes.PermissionEscalation,
                    localizer["role.tenantLacksPermission", new { permission = permissionCode }]
                );
            }

            var effectiveScope = string.IsNullOrWhiteSpace(scope) ? null : scope.Trim();
            var effectiveRestrictions = NormalizeRestrictedFields(restrictions);
            string? effectiveRecordScope = null;
            if (!string.IsNullOrWhiteSpace(recordScope))
            {
                var trimmedRecordScope = recordScope.Trim().ToLowerInvariant();
                if (!RecordScopeNames.ValidCanonicalValues.Contains(trimmedRecordScope))
                {
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        $"Unsupported record scope '{recordScope}' for permission '{permissionCode}'."
                    );
                }

                effectiveRecordScope = trimmedRecordScope;
            }

            if (!currentUser.IsSystemProtectedAdmin)
            {
                // Anti-escalation on RecordScope: a caller holding an explicit narrower RecordScope
                // (e.g. "own" or "team") cannot grant "tenant_all" or a broader RecordScope to a role.
                if (
                    effectiveRecordScope is not null
                    && currentUser.PermissionRecordScopes.TryGetValue(
                        permissionCode,
                        out var callerRecordScopeRaw
                    )
                    && RecordScopeNames.TryParse(callerRecordScopeRaw, out var callerRecordScope)
                    && RecordScopeNames.TryParse(effectiveRecordScope, out var requestedRecordScope)
                    && !BoundGrantEvaluator.ScopeDominates(callerRecordScope, requestedRecordScope)
                )
                {
                    return Error.Forbidden(
                        ErrorCodes.PermissionEscalation,
                        localizer["role.permissionEscalation", new { permission = permissionCode }]
                    );
                }
                if (
                    !string.IsNullOrWhiteSpace(effectiveScope)
                    && AccountScopePolicyHelper.ScopeRank(effectiveScope) >= 3
                )
                {
                    return Error.Forbidden(
                        ErrorCodes.PermissionEscalation,
                        localizer["role.permissionEscalation", new { permission = permissionCode }]
                    );
                }

                if (currentUser.PermissionScopes.TryGetValue(permissionCode, out var callerScope))
                {
                    if (string.IsNullOrWhiteSpace(effectiveScope))
                    {
                        effectiveScope = callerScope;
                    }
                    else if (
                        AccountScopePolicyHelper.ScopeRank(effectiveScope)
                        > AccountScopePolicyHelper.ScopeRank(callerScope)
                    )
                    {
                        return Error.Forbidden(
                            ErrorCodes.PermissionEscalation,
                            localizer[
                                "role.permissionEscalation",
                                new { permission = permissionCode }
                            ]
                        );
                    }
                }

                var callerRestricted = currentUser
                    .RestrictedFields.Where(kv =>
                        string.Equals(
                            kv.Key,
                            permission.Resource,
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                    .SelectMany(kv => kv.Value)
                    .ToList();
                if (callerRestricted.Count > 0)
                {
                    effectiveRestrictions = NormalizeRestrictedFields(
                        (effectiveRestrictions ?? []).Concat(callerRestricted)
                    );
                }
            }

            validAssignments.Add((permissionId, effectiveScope, effectiveRestrictions, effectiveRecordScope));
        }

        // R6 required custom field guard: reject before any persistence mutation.
        var requiredFieldError = await ValidateRequiredCustomFieldsAsync(
            validAssignments,
            permissionsById,
            requiredFields,
            localizer,
            ct
        );
        if (requiredFieldError is not null)
        {
            return requiredFieldError;
        }

        var newPermissionCodes = new HashSet<string>(
            validAssignments.Select(a =>
            {
                var p = permissionsById[a.PermissionId];
                return $"{p.Resource}.{p.Action}";
            }),
            StringComparer.OrdinalIgnoreCase
        );

        return (validAssignments, newPermissionCodes);
    }
}
