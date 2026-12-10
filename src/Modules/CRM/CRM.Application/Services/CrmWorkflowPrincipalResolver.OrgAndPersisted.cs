using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Common;
using CRM.Application.DTOs.Workflows;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Services;

/// <summary>
/// Persisted <see cref="CrmApprovalDecision"/> payload-hash verification, role threshold checks,
/// and HRMS/OrganizationCore principal resolution for <see cref="CrmWorkflowPrincipalResolver"/>.
/// </summary>
public static partial class CrmWorkflowPrincipalResolver
{
    public static async Task<(
        bool HasValidPersistedApproval,
        HashSet<string> ValidApprovedRoles
    )> ResolveValidPersistedApprovalsAsync(
        ICrmApprovalDecisionRepository? approvalRepository,
        Guid tenantId,
        CrmOpportunity opportunity,
        string fromStageKey,
        string toStageKey,
        CancellationToken ct,
        IReadOnlyList<CrmWorkflowRoleDefinition>? configuredRoles = null
    )
    {
        var approvedRoles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (approvalRepository is null)
        {
            return (false, approvedRoles);
        }

        var decisions = await approvalRepository.GetByOpportunityAsync(
            tenantId,
            opportunity.Id,
            ct
        );
        if (decisions is null || decisions.Count == 0)
        {
            return (false, approvedRoles);
        }

        var matchingByRole = decisions
            .Where(d =>
                !d.IsDeleted
                && string.Equals(d.FromStageKey, fromStageKey, StringComparison.OrdinalIgnoreCase)
                && string.Equals(d.ToStageKey, toStageKey, StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(d.RoleKey)
            )
            .GroupBy(d => d.RoleKey.Trim(), StringComparer.OrdinalIgnoreCase);

        foreach (var group in matchingByRole)
        {
            var latest = group.OrderByDescending(d => d.DecidedAtUtc).First();
            if (latest.Status != CrmApprovalDecisionStatus.Approved)
            {
                continue;
            }

            var expectedHash = ComputeApprovalPayloadHash(
                tenantId,
                opportunity.Id,
                fromStageKey,
                toStageKey,
                group.Key,
                opportunity.EstimatedAmount,
                opportunity.CurrencyCode
            );

            if (
                !string.IsNullOrWhiteSpace(latest.PayloadHash)
                && !string.Equals(
                    latest.PayloadHash,
                    expectedHash,
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                continue; // Commercial terms changed since approval — stale approval invalidated
            }

            if (
                configuredRoles is { Count: > 0 }
                && !DoesRoleChainCoverAmount(
                    group.Key,
                    configuredRoles,
                    opportunity.EstimatedAmount
                )
            )
            {
                continue; // Role threshold lowered below deal amount
            }

            approvedRoles.Add(group.Key);
        }

        return (approvedRoles.Count > 0, approvedRoles);
    }

    public static async Task<(
        Guid? OwnerManagerUserId,
        Guid? TeamLeadUserId
    )> ResolveOrgPrincipalsAsync(
        Guid tenantId,
        Guid? ownerUserId,
        Guid? ownerTeamId,
        IStaffReader? staffReader,
        ITeamMembershipReader? teamMembershipReader,
        CancellationToken ct
    )
    {
        Guid? ownerManagerUserId = null;
        Guid? teamLeadUserId = null;

        if (ownerUserId.HasValue && ownerUserId.Value != Guid.Empty && staffReader is not null)
        {
            ownerManagerUserId = await staffReader.GetManagerUserIdForUserAsync(
                tenantId,
                ownerUserId.Value,
                ct
            );
        }

        if (
            ownerTeamId.HasValue
            && ownerTeamId.Value != Guid.Empty
            && teamMembershipReader is not null
        )
        {
            teamLeadUserId = await teamMembershipReader.GetTeamLeadAdminIdAsync(
                tenantId,
                ownerTeamId.Value,
                ct
            );
        }

        return (ownerManagerUserId, teamLeadUserId);
    }

    private static CrmWorkflowRoleDefinition? ResolveHoldingRoleOrBackup(
        CrmWorkflowRoleDefinition targetRole,
        IReadOnlyList<CrmWorkflowRoleDefinition> configuredRoles,
        HashSet<string> callerEffectiveRoles
    )
    {
        if (callerEffectiveRoles.Contains(targetRole.Key))
        {
            return targetRole;
        }

        if (string.IsNullOrWhiteSpace(targetRole.BackupRoleKey))
        {
            return null;
        }

        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { targetRole.Key };
        var nextKey = targetRole.BackupRoleKey;
        while (!string.IsNullOrWhiteSpace(nextKey) && visited.Add(nextKey))
        {
            var backupDef = configuredRoles.FirstOrDefault(r =>
                string.Equals(r.Key, nextKey, StringComparison.OrdinalIgnoreCase)
            );
            if (backupDef is null)
            {
                break;
            }

            if (callerEffectiveRoles.Contains(backupDef.Key))
            {
                return backupDef;
            }

            nextKey = backupDef.BackupRoleKey;
        }

        return null;
    }

    internal static bool DoesRoleChainCoverAmount(
        string roleKey,
        IReadOnlyList<CrmWorkflowRoleDefinition> configuredRoles,
        decimal estimatedAmount
    )
    {
        var def = configuredRoles.FirstOrDefault(r =>
            string.Equals(r.Key, roleKey, StringComparison.OrdinalIgnoreCase)
        );
        if (def is null)
        {
            return true;
        }

        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (def is not null && visited.Add(def.Key))
        {
            if (
                !def.MaxApprovalThresholdAmount.HasValue
                || estimatedAmount <= def.MaxApprovalThresholdAmount.Value
            )
            {
                return true;
            }

            def = !string.IsNullOrWhiteSpace(def.BackupRoleKey)
                ? configuredRoles.FirstOrDefault(r =>
                    string.Equals(r.Key, def.BackupRoleKey, StringComparison.OrdinalIgnoreCase)
                )
                : null;
        }

        return false;
    }
}
