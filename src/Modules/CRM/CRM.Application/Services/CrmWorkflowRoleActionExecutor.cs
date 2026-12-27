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
/// Executes opt-in workflow <c>action.assign_role_action</c> stage-handoff rules:
/// resolves configured <c>pipe_role:*</c>, <c>role:*</c>, or organizational principals
/// (<c>principal:record.owner_manager</c>, <c>principal:record.team_lead</c>),
/// creates an auditable role-tagged <see cref="CrmSalesActivity"/>, dispatches bilingual
/// action notifications to target role members, and optionally performs governed ownership
/// transfer when <c>reassignOwner=true</c>.
/// </summary>
public static partial class CrmWorkflowRoleActionExecutor
{
    public static async Task ExecuteOpportunityRoleActionAsync(
        CrmOpportunity opportunity,
        CrmPipelineStage targetStage,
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

        var stageLabelEn = targetStage.LabelEn ?? targetStage.StageKey;
        var stageLabelAr = targetStage.LabelAr ?? stageLabelEn;
        var actionTitle = ResolveParam(rule.Parameters, "actionTitle", "taskSubject")
            ?? $"Action required for stage {stageLabelEn}";
        var dueInDays = ResolveParam(rule.Parameters, "dueInDays") ?? "2";
        var reassignOwner = string.Equals(
            ResolveParam(rule.Parameters, "reassignOwner"),
            "true",
            StringComparison.OrdinalIgnoreCase
        );

        var recipientIds = await ResolveRecipientUserIdsAsync(
            targetRoleKey.Trim(),
            tenantId,
            opportunity.OwnerUserId,
            opportunity.OwnerTeamId,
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
                OpportunityId = opportunity.Id,
                AccountId = opportunity.AccountId,
                LeadId = opportunity.LeadId,
                CanonicalContactId = opportunity.CanonicalContactId,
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
                        targetStageKey = targetStage.StageKey,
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

        var encryptedOppId = idEncryption.Encrypt(opportunity.Id);
        var actionUrl = $"/crm/opportunities/{encryptedOppId}";
        var actorDisplay = currentUser.Username ?? "CRM Workflow Engine";
        var oppTitle = opportunity.Title;
        var oppId = opportunity.Id;
        var targetStageKey = targetStage.StageKey;
        var parsedDueDays = int.TryParse(dueInDays, out var d) && d > 0 ? d : 2;
        var dueAtUtc = DateTime.UtcNow.AddDays(parsedDueDays);
        var oppStageNotice = async (CancellationToken postCt) =>
        {
            if (followUpTaskService is not null && recipientIds.Count > 0)
            {
                var keyHash = CrmIdempotencyHelper.ComputeSha256(
                    $"opp-role-task:{oppId:N}:{targetStageKey}:{recipientIds[0]:N}"
                );
                await followUpTaskService.CreateFollowUpWorkItemAsync(
                    "crm.opportunity",
                    oppId,
                    actionTitle,
                    $"Workflow stage handoff assigned to '{targetRoleKey.Trim()}' for stage '{stageLabelEn}'.",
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
                        title: $"Action Required: {oppTitle}",
                        body: $"{actionTitle} — stage {stageLabelEn} requires attention from {targetRoleKey.Trim()}.",
                        type: NotificationType.Info,
                        target: NotificationTarget.User,
                        userId: recipientId,
                        tenantId: tenantId,
                        category: NotificationCategory.General,
                        actionUrl: actionUrl,
                        ct: postCt,
                        idempotencyKey: $"crm:opp:roleaction:{oppId:N}:{targetStageKey}:{recipientId:N}",
                        titleEn: $"Action Required: {oppTitle}",
                        titleAr: $"إجراء مطلوب: {oppTitle}",
                        bodyEn: $"{actionTitle} — stage {stageLabelEn} requires attention from {targetRoleKey.Trim()}.",
                        bodyAr: $"{actionTitle} — تتطلب مرحلة {stageLabelAr} إجراءً من الدور {targetRoleKey.Trim()}."
                    );
                }
            }
        };

        if (postCommitActions is not null)
        {
            postCommitActions.Add(oppStageNotice);
        }
        else
        {
            await oppStageNotice(ct);
        }

        if (reassignOwner && recipientIds.Count == 1 && recipientIds[0] != Guid.Empty)
        {
            var newOwnerId = recipientIds[0];
            var previousOwnerId = opportunity.OwnerUserId;
            if (previousOwnerId != newOwnerId)
            {
                var handoffReason =
                    $"Workflow role handoff ({targetRoleKey.Trim()}) on stage transition to {stageLabelEn}";
                opportunity.OwnerUserId = newOwnerId;
                opportunity.AdvanceRowVersion();

                await CrmOwnershipTransferGovernanceService.RecordOwnershipAuditActivityAsync(
                    activityRepository,
                    tenantId,
                    "opportunity",
                    opportunity.Id,
                    opportunity.Id,
                    opportunity.LeadId,
                    opportunity.AccountId,
                    opportunity.CanonicalContactId,
                    previousOwnerId,
                    newOwnerId,
                    opportunity.OwnerTeamId,
                    opportunity.OwnerTeamId,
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
                        "opportunity",
                        oppTitle,
                        actionUrl,
                        $"wf-{oppId:N}-{targetStageKey}",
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
