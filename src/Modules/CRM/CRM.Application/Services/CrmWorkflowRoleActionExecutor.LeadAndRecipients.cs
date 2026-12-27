using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using Core.Domain.Enums;
using CRM.Application.Common;
using CRM.Application.DTOs.Workflows;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Services;

/// <summary>
/// Lead handoff execution and role recipient resolution helpers for <see cref="CrmWorkflowRoleActionExecutor"/>.
/// </summary>
public static partial class CrmWorkflowRoleActionExecutor
{
    public static async Task ExecuteLeadRoleActionAsync(
        CrmLead lead,
        CrmPipelineStage? targetStage,
        WorkflowTransitionSpec? matchedTransition,
        WorkflowRuleSpec? rule,
        Guid tenantId,
        Guid callerUserId,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICrmSalesActivityRepository? activityRepository,
        ICrmSettingsRepository? settingsRepository,
        IStaffReader? staffReader,
        ITeamMembershipReader? teamMembershipReader,
        ICrmTenantUserLookupReader? tenantUserLookupReader,
        INotificationService? notificationService,
        CancellationToken ct,
        ICrmFollowUpTaskService? followUpTaskService = null,
        List<Func<CancellationToken, Task>>? postCommitActions = null
    )
    {
        if (rule?.Parameters is null)
        {
            return;
        }

        var targetRoleKey = ResolveParam(rule.Parameters, "targetRoleKey", "roleKey", "roles");
        if (string.IsNullOrWhiteSpace(targetRoleKey))
        {
            return;
        }

        var stageKey = targetStage?.StageKey ?? lead.StageKey ?? "updated";
        var stageLabelEn = targetStage?.LabelEn ?? stageKey;
        var stageLabelAr = targetStage?.LabelAr ?? stageLabelEn;
        var actionTitle = ResolveParam(rule.Parameters, "actionTitle", "taskSubject")
            ?? $"Action required for lead stage {stageLabelEn}";
        var dueInDays = ResolveParam(rule.Parameters, "dueInDays") ?? "2";
        var reassignOwner = string.Equals(
            ResolveParam(rule.Parameters, "reassignOwner"),
            "true",
            StringComparison.OrdinalIgnoreCase
        );

        var recipientIds = await ResolveRecipientUserIdsAsync(
            targetRoleKey.Trim(),
            tenantId,
            lead.OwnerUserId,
            lead.OwnerTeamId,
            settingsRepository,
            staffReader,
            teamMembershipReader,
            tenantUserLookupReader,
            idEncryption,
            ct
        );

        if (activityRepository is not null)
        {
            var activity = new CrmSalesActivity
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                LeadId = lead.Id,
                OpportunityId = lead.ConvertedOpportunityId,
                AccountId = lead.AccountId,
                CanonicalContactId = lead.VerifiedContactId ?? lead.OrganizationContactId ?? lead.PersonContactId,
                ActivityKind = SalesActivityKind.FollowUpLinked,
                Summary = actionTitle,
                BodyText =
                    $"Workflow stage handoff assigned to '{targetRoleKey.Trim()}' for stage '{stageLabelEn}' (Due in {dueInDays} days).",
                MetadataJson = JsonSerializer.Serialize(
                    new
                    {
                        autoCreatedByWorkflow = true,
                        actionType = "assign_role_action",
                        assignedRoleKey = targetRoleKey.Trim(),
                        assignedUserIds = recipientIds,
                        dueInDays,
                        targetStageKey = stageKey,
                        transitionId = matchedTransition?.Id,
                        reassignOwner,
                    }
                ),
                ContainsPii = false,
                ActorUserId = callerUserId,
                ActorDisplaySnapshot = currentUser.Username ?? "CRM Workflow Engine",
                OccurredAtUtc = DateTime.UtcNow,
                IsActive = true,
            };
            await activityRepository.AddAsync(activity, ct);
        }

        var encryptedLeadId = idEncryption.Encrypt(lead.Id);
        var actionUrl = $"/crm/leads/{encryptedLeadId}";
        var actorDisplay = currentUser.Username ?? "CRM Workflow Engine";
        var leadLabel = string.IsNullOrWhiteSpace(lead.Title) ? "Lead" : lead.Title;
        var leadId = lead.Id;
        var parsedDueDays = int.TryParse(dueInDays, out var d) && d > 0 ? d : 2;
        var dueAtUtc = DateTime.UtcNow.AddDays(parsedDueDays);
        var leadNotice = async (CancellationToken postCt) =>
        {
            if (followUpTaskService is not null && recipientIds.Count > 0)
            {
                var keyHash = CrmIdempotencyHelper.ComputeSha256(
                    $"lead-role-task:{leadId:N}:{stageKey}:{recipientIds[0]:N}"
                );
                await followUpTaskService.CreateFollowUpWorkItemAsync(
                    "crm.lead",
                    leadId,
                    actionTitle,
                    $"Workflow stage handoff assigned to '{targetRoleKey.Trim()}' for lead stage '{stageLabelEn}'.",
                    recipientIds[0],
                    dueAtUtc,
                    keyHash,
                    keyHash,
                    postCt
                );
            }

            if (notificationService is not null && recipientIds.Count > 0)
            {
                foreach (var recipientId in recipientIds)
                {
                    if (recipientId == Guid.Empty)
                    {
                        continue;
                    }

                    await notificationService.SendAsync(
                        title: $"Action Required: {leadLabel}",
                        body: $"{actionTitle} — lead stage {stageLabelEn} requires attention from {targetRoleKey.Trim()}.",
                        type: NotificationType.Info,
                        target: NotificationTarget.User,
                        userId: recipientId,
                        tenantId: tenantId,
                        category: NotificationCategory.General,
                        actionUrl: actionUrl,
                        ct: postCt,
                        idempotencyKey: $"crm:lead:roleaction:{leadId:N}:{stageKey}:{recipientId:N}",
                        titleEn: $"Action Required: {leadLabel}",
                        titleAr: $"إجراء مطلوب: {leadLabel}",
                        bodyEn: $"{actionTitle} — lead stage {stageLabelEn} requires attention from {targetRoleKey.Trim()}.",
                        bodyAr: $"{actionTitle} — تتطلب مرحلة العميل المحتمل {stageLabelAr} إجراءً من الدور {targetRoleKey.Trim()}."
                    );
                }
            }
        };

        if (postCommitActions is not null)
        {
            postCommitActions.Add(leadNotice);
        }
        else
        {
            await leadNotice(ct);
        }

        if (reassignOwner && recipientIds.Count == 1 && recipientIds[0] != Guid.Empty)
        {
            var newOwnerId = recipientIds[0];
            var previousOwnerId = lead.OwnerUserId;
            if (previousOwnerId != newOwnerId)
            {
                var handoffReason =
                    $"Workflow role handoff ({targetRoleKey.Trim()}) on lead stage transition to {stageLabelEn}";
                lead.OwnerUserId = newOwnerId;
                lead.AdvanceRowVersion();

                await CrmOwnershipTransferGovernanceService.RecordOwnershipAuditActivityAsync(
                    activityRepository,
                    tenantId,
                    "lead",
                    lead.Id,
                    lead.ConvertedOpportunityId,
                    lead.Id,
                    lead.AccountId,
                    lead.VerifiedContactId ?? lead.OrganizationContactId ?? lead.PersonContactId,
                    previousOwnerId,
                    newOwnerId,
                    lead.OwnerTeamId,
                    lead.OwnerTeamId,
                    callerUserId,
                    actorDisplay,
                    null,
                    handoffReason,
                    ct
                );

                var xferNotice = (CancellationToken postCt) =>
                    CrmOwnershipTransferGovernanceService.DispatchOwnershipTransferNotificationsAsync(
                        notificationService,
                        tenantId,
                        "lead",
                        leadLabel,
                        actionUrl,
                        $"wf-{leadId:N}-{stageKey}",
                        previousOwnerId,
                        newOwnerId,
                        callerUserId,
                        actorDisplay,
                        null,
                        handoffReason,
                        postCt
                    );
                if (postCommitActions is not null)
                {
                    postCommitActions.Add(xferNotice);
                }
                else
                {
                    await xferNotice(ct);
                }
            }
        }
    }
}
