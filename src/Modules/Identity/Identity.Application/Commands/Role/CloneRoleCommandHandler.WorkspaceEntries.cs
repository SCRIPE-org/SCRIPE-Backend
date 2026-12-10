using System.Text.Json;
using Identity.Application.Queries.Menu;
using Identity.Application.Services;
using Identity.Domain.Entities;
using WorkspaceEntity = Identity.Domain.Entities.Workspace;

namespace Identity.Application.Commands.Role;

/// <summary>
/// Partial helper for <see cref="CloneRoleCommandHandler"/> copying permission-verified
/// <see cref="RoleWorkspaceEntryPolicy"/> records onto newly cloned roles.
/// </summary>
public sealed partial class CloneRoleCommandHandler
{
    private async Task CloneWorkspaceEntryPoliciesAsync(
        Identity.Domain.Entities.Role sourceRole,
        Identity.Domain.Entities.Role newRole,
        HashSet<string> clonedPermissionCodes,
        CancellationToken ct
    )
    {
        if (sourceRole.IsTenantSuperAdmin || _roleWorkspaceEntryPolicyRepository is null)
            return;

        var sourcePolicies = await _roleWorkspaceEntryPolicyRepository.GetByRoleIdAsync(
            sourceRole.Id,
            ct
        );
        if (sourcePolicies.Count == 0)
            return;

        foreach (var sourcePolicy in sourcePolicies)
        {
            if (
                sourcePolicy.IsDeleted
                || sourcePolicy.Workspace is not { IsEnabled: true, IsDeleted: false } workspace
                || sourcePolicy.MenuItem is not { IsActive: true, IsDeleted: false } item
                || item.WorkspaceId != sourcePolicy.WorkspaceId
            )
            {
                continue;
            }

            if (_landingTargetValidator is not null)
            {
                var validation = await _landingTargetValidator.ValidateWorkspaceEntryForRoleAsync(
                    workspace.Key,
                    $"menu:{item.Slug}",
                    sourceRole.TenantId,
                    clonedPermissionCodes,
                    isSystemRole: false,
                    ct
                );
                if (validation.IsFailure)
                    continue;
            }
            else if (
                !IsInlineClonePolicyCompatible(
                    workspace,
                    item,
                    sourceRole.TenantId,
                    clonedPermissionCodes
                )
            )
            {
                continue;
            }

            var clonedPolicy = RoleWorkspaceEntryPolicy.Create(
                newRole.Id,
                sourcePolicy.WorkspaceId,
                sourcePolicy.MenuItemId,
                sourcePolicy.IsEnforced
            );
            await _roleWorkspaceEntryPolicyRepository.AddAsync(clonedPolicy, ct);
        }
    }

    private static bool IsInlineClonePolicyCompatible(
        WorkspaceEntity workspace,
        MenuItem item,
        Guid? roleTenantId,
        HashSet<string> clonedPermissionCodes
    )
    {
        if (!LandingTargetValidator.IsValidStaticLeafHref(item.Href))
            return false;

        if (
            roleTenantId.HasValue
            && (
                workspace.ContextScope == WorkspaceContextScope.PlatformOnly
                || item.RequiresPlatformContext
            )
        )
        {
            return false;
        }

        if (
            !roleTenantId.HasValue
            && (
                workspace.ContextScope == WorkspaceContextScope.TenantOnly
                || item.RequiresTenantContext
            )
        )
        {
            return false;
        }

        if (
            !string.IsNullOrWhiteSpace(workspace.RequiredPermission)
            && !MenuPermissionEvaluator.HasResourceViewPermission(
                workspace.RequiredPermission,
                clonedPermissionCodes
            )
        )
        {
            return false;
        }

        return MenuPermissionEvaluator.HasResourceViewPermission(
            item.Resource,
            clonedPermissionCodes
        );
    }

    private List<RolePermission> BuildClonedRolePermissions(
        Guid newRoleId,
        List<RolePermission> sourceRolePermissions,
        bool isSystemProtected
    )
    {
        return sourceRolePermissions
            .Select(rp =>
            {
                var permCode = $"{rp.Permission!.Resource}.{rp.Permission!.Action}";
                var scopeOverride = rp.ScopeOverride;
                if (!isSystemProtected)
                {
                    if (
                        !string.IsNullOrWhiteSpace(scopeOverride)
                        && AccountScopePolicyHelper.ScopeRank(scopeOverride) >= 3
                    )
                    {
                        scopeOverride = "own_tenant";
                    }
                    if (_currentUser.PermissionScopes.TryGetValue(permCode, out var callerScope))
                    {
                        if (
                            string.IsNullOrWhiteSpace(scopeOverride)
                            || AccountScopePolicyHelper.ScopeRank(scopeOverride)
                                > AccountScopePolicyHelper.ScopeRank(callerScope)
                        )
                        {
                            scopeOverride = callerScope;
                        }
                    }
                }

                var mergedRestrictions = AccountScopePolicyHelper.ParseStringListJson(
                    rp.RestrictedFieldsJson
                );
                if (!isSystemProtected)
                {
                    var callerRestricted = _currentUser
                        .RestrictedFields.Where(kv =>
                            string.Equals(
                                kv.Key,
                                rp.Permission.Resource,
                                StringComparison.OrdinalIgnoreCase
                            )
                        )
                        .SelectMany(kv => kv.Value);
                    mergedRestrictions =
                        RolePermissionAssignmentValidator.NormalizeRestrictedFields(
                            mergedRestrictions.Concat(callerRestricted)
                        ) ?? [];
                }

                var recordScope = rp.RecordScope;
                if (!isSystemProtected && !string.IsNullOrWhiteSpace(recordScope))
                {
                    if (
                        Core.Application.Authorization.RecordScopeNames.TryParse(
                            recordScope,
                            out var requestedRs
                        )
                    )
                    {
                        if (
                            _currentUser.PermissionRecordScopes.TryGetValue(
                                permCode,
                                out var callerRsRaw
                            )
                            && Core.Application.Authorization.RecordScopeNames.TryParse(
                                callerRsRaw,
                                out var callerRs
                            )
                        )
                        {
                            if (
                                requestedRs != callerRs
                                && !Core.Application.Authorization.BoundGrantEvaluator.ScopeDominates(
                                    callerRs,
                                    requestedRs
                                )
                            )
                            {
                                recordScope =
                                    Core.Application.Authorization.RecordScopeNames.ToCanonicalString(
                                        callerRs
                                    );
                            }
                        }
                        else if (!_currentUser.IsSuperAdmin)
                        {
                            recordScope = Core.Application.Authorization.RecordScopeNames.Own;
                        }
                    }
                }

                var normalized = RolePermissionAssignmentValidator.NormalizeRestrictedFields(
                    mergedRestrictions
                );
                return new RolePermission
                {
                    Id = Guid.NewGuid(),
                    RoleId = newRoleId,
                    PermissionId = rp.PermissionId,
                    ScopeOverride = scopeOverride,
                    RecordScope = recordScope,
                    RestrictedFieldsJson = normalized is { Count: > 0 }
                        ? JsonSerializer.Serialize(normalized)
                        : null,
                    IsActive = true,
                };
            })
            .ToList();
    }
}
