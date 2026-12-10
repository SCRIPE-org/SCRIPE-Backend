using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Common;
using CRM.Application.DTOs.Workflows;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Services;

/// <summary>
/// Approval authority verification (anti-spoofing and monetary threshold enforcement),
/// persisted <see cref="CrmApprovalDecision"/> payload-hash verification, and HRMS/OrganizationCore
/// principal resolution for <see cref="CrmWorkflowPrincipalResolver"/>.
/// </summary>
public static partial class CrmWorkflowPrincipalResolver
{
    public static Error? ValidateApprovalAuthority(
        string requestedRoleKey,
        decimal estimatedAmount,
        string currencyCode,
        ICurrentUser currentUser,
        IReadOnlyList<CrmWorkflowRoleDefinition> configuredRoles,
        HashSet<string> callerEffectiveRoles,
        Guid? ownerManagerUserId,
        Guid? teamLeadUserId
    )
    {
        if (currentUser.IsSystemProtectedAdmin)
        {
            return null;
        }

        var normalizedKey = requestedRoleKey.Trim();
        if (
            string.Equals(
                normalizedKey,
                "principal:record.owner_manager",
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            if (
                currentUser.Id.HasValue
                && ownerManagerUserId.HasValue
                && currentUser.Id.Value == ownerManagerUserId.Value
            )
            {
                return null;
            }

            return Error.Forbidden(
                "CRM_APPROVAL_ROLE_FORBIDDEN",
                "Only the record owner's reporting manager can approve under principal:record.owner_manager."
            );
        }

        if (
            string.Equals(
                normalizedKey,
                "principal:record.team_lead",
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            if (
                currentUser.Id.HasValue
                && teamLeadUserId.HasValue
                && currentUser.Id.Value == teamLeadUserId.Value
            )
            {
                return null;
            }

            return Error.Forbidden(
                "CRM_APPROVAL_ROLE_FORBIDDEN",
                "Only the assigned team lead can approve under principal:record.team_lead."
            );
        }

        var matchingDef = configuredRoles.FirstOrDefault(r =>
            string.Equals(r.Key, normalizedKey, StringComparison.OrdinalIgnoreCase)
        );

        if (matchingDef is not null)
        {
            var effectiveApproverDef = ResolveHoldingRoleOrBackup(
                matchingDef,
                configuredRoles,
                callerEffectiveRoles
            );

            if (effectiveApproverDef is null)
            {
                return Error.Forbidden(
                    "CRM_APPROVAL_ROLE_FORBIDDEN",
                    $"You are not an authorized member of workflow approval role '{matchingDef.NameEn}' ({matchingDef.Key})."
                );
            }

            if (
                effectiveApproverDef.MaxApprovalThresholdAmount.HasValue
                && estimatedAmount > effectiveApproverDef.MaxApprovalThresholdAmount.Value
            )
            {
                var escalationHint = !string.IsNullOrWhiteSpace(effectiveApproverDef.BackupRoleKey)
                    ? $" Escalation required to '{effectiveApproverDef.BackupRoleKey}'."
                    : string.Empty;

                return Error.Forbidden(
                    "CRM_APPROVAL_THRESHOLD_EXCEEDED",
                    $"Deal value ({estimatedAmount:0.##} {currencyCode}) exceeds approval limit ({effectiveApproverDef.MaxApprovalThresholdAmount.Value:0.##} {currencyCode}) for '{effectiveApproverDef.NameEn}'.{escalationHint}"
                );
            }

            return null;
        }

        if (
            callerEffectiveRoles.Contains(normalizedKey)
            || currentUser.IsSuperAdmin
            || currentUser.HasPermission("crm.opportunities.stage.override")
        )
        {
            return null;
        }

        return Error.Forbidden(
            "CRM_APPROVAL_ROLE_FORBIDDEN",
            $"You do not hold the required approval role '{normalizedKey}'."
        );
    }

    public static string ComputeApprovalPayloadHash(
        Guid tenantId,
        Guid opportunityId,
        string fromStageKey,
        string toStageKey,
        string roleKey,
        decimal estimatedAmount,
        string? currencyCode
    )
    {
        var fingerprint =
            $"{tenantId:N}|{opportunityId:N}|{fromStageKey}|{toStageKey}|{roleKey}|{estimatedAmount:0.00}|{currencyCode}";
        return CrmIdempotencyHelper.ComputeSha256(fingerprint);
    }

    public static async Task<(
        bool HasValidPersistedApproval,
        HashSet<string> ValidApprovedRoles
    )> ResolveValidPersistedApprovalsAsync(
        ICrmApprovalDecisionRepository? approvalRepository,
        Guid tenantId,
        CrmOpportunity opportunity,
        string fromStageKey,
        string toStageKey,
        CancellationToken ct
    )
    {
        var approvedRoles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (approvalRepository is null)
        {
            return (false, approvedRoles);
        }

        var decisions = await approvalRepository.GetByOpportunityAsync(tenantId, opportunity.Id, ct);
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
}
