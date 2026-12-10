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
        Guid? teamLeadUserId,
        Guid? recordOwnerUserId = null,
        Guid? recordCreatorUserId = null,
        bool isPipelineManager = false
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
                "principal:record.owner",
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return
                currentUser.Id.HasValue
                && recordOwnerUserId.HasValue
                && currentUser.Id.Value == recordOwnerUserId.Value
                ? null
                : Error.Forbidden(
                    "CRM_APPROVAL_ROLE_FORBIDDEN",
                    "Only the record owner can approve under principal:record.owner."
                );
        }

        if (
            string.Equals(
                normalizedKey,
                "principal:record.creator",
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return
                currentUser.Id.HasValue
                && recordCreatorUserId.HasValue
                && currentUser.Id.Value == recordCreatorUserId.Value
                ? null
                : Error.Forbidden(
                    "CRM_APPROVAL_ROLE_FORBIDDEN",
                    "Only the record creator can approve under principal:record.creator."
                );
        }

        if (
            string.Equals(
                normalizedKey,
                "principal:pipeline.manager",
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return isPipelineManager
                ? null
                : Error.Forbidden(
                    "CRM_APPROVAL_ROLE_FORBIDDEN",
                    "Only a Pipeline Manager can approve under principal:pipeline.manager."
                );
        }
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
}
