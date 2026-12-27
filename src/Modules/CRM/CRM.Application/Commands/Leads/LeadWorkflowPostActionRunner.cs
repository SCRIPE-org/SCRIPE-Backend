using System.Globalization;
using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using CRM.Application.Common;
using CRM.Application.DTOs.Workflows;
using CRM.Application.Services;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Executes workflow post-actions (field mutations, follow-up tasks, webhook events) for <see cref="MoveLeadStageCommandHandler"/>.
/// </summary>
internal static class LeadWorkflowPostActionRunner
{
    public static async Task ExecuteLeadPostActionsAsync(
        CrmLead lead,
        CrmPipelineStage? targetStage,
        WorkflowEvaluationResult? evalResult,
        Guid tenantId,
        Guid callerUserId,
        ICurrentUser currentUser,
        ICrmSalesActivityRepository? activityRepository,
        CancellationToken ct,
        IIdEncryptionService? idEncryption = null,
        ICrmSettingsRepository? settingsRepository = null,
        IStaffReader? staffReader = null,
        ITeamMembershipReader? teamMembershipReader = null,
        ICrmTenantUserLookupReader? tenantUserLookupReader = null,
        INotificationService? notificationService = null,
        ICrmFollowUpTaskService? followUpTaskService = null,
        List<Func<CancellationToken, Task>>? postCommitActions = null,
        string? pipelineKey = null,
        string? fromStageKey = null
    )
    {
        if (evalResult is null)
            return;

        var rules = evalResult.MatchedTransition?.Rules ?? Array.Empty<WorkflowRuleSpec>();
        var postActions = evalResult.PostActionsToExecute?.ToList() ?? new List<string>();
        var utcNow = DateTime.UtcNow;
        var stageLabel = targetStage?.LabelEn ?? lead.StageKey ?? "Updated Stage";

        foreach (var actionKey in postActions)
        {
            var rule = rules.FirstOrDefault(r =>
                string.Equals(r.RuleTypeKey, actionKey, StringComparison.OrdinalIgnoreCase)
            );

            if (
                string.Equals(actionKey, "action.update_field", StringComparison.OrdinalIgnoreCase)
                && rule?.Parameters != null
            )
            {
                ApplyFieldUpdateAction(lead, rule.Parameters);
            }
            else if (
                string.Equals(
                    actionKey,
                    "action.create_followup_task",
                    StringComparison.OrdinalIgnoreCase
                )
                && activityRepository != null
            )
            {
                await AddFollowUpTaskActivityAsync(
                    lead,
                    targetStage,
                    evalResult,
                    rule,
                    stageLabel,
                    tenantId,
                    callerUserId,
                    currentUser,
                    utcNow,
                    activityRepository,
                    followUpTaskService,
                    postCommitActions,
                    ct
                );
            }
            else if (
                string.Equals(
                    actionKey,
                    "action.assign_role_action",
                    StringComparison.OrdinalIgnoreCase
                )
                && idEncryption != null
            )
            {
                await CrmWorkflowRoleActionExecutor.ExecuteLeadRoleActionAsync(
                    lead,
                    targetStage,
                    evalResult.MatchedTransition,
                    rule,
                    tenantId,
                    callerUserId,
                    currentUser,
                    idEncryption,
                    activityRepository,
                    settingsRepository,
                    staffReader,
                    teamMembershipReader,
                    tenantUserLookupReader,
                    notificationService,
                    ct,
                    followUpTaskService,
                    postCommitActions
                );
            }
            else if (
                string.Equals(
                    actionKey,
                    "action.emit_event_webhook",
                    StringComparison.OrdinalIgnoreCase
                ) && !string.IsNullOrWhiteSpace(evalResult.DomainEventToEmit)
            )
            {
                lead.RaiseWorkflowTransitionEvent(
                    pipelineKey ?? "lead.default",
                    fromStageKey ?? lead.StageKey ?? "lead.new",
                    targetStage?.StageKey ?? lead.StageKey ?? "updated",
                    evalResult.DomainEventToEmit,
                    callerUserId,
                    utcNow
                );
                if (activityRepository != null)
                {
                    await AddWebhookEventActivityAsync(
                        lead,
                        targetStage,
                        evalResult,
                        stageLabel,
                        tenantId,
                        callerUserId,
                        currentUser,
                        utcNow,
                        activityRepository,
                        ct
                    );
                }
            }
        }
    }

    private static void ApplyFieldUpdateAction(
        CrmLead lead,
        IReadOnlyDictionary<string, string> parameters
    )
    {
        parameters.TryGetValue("fieldKey", out var fieldKey);
        parameters.TryGetValue("value", out var val);
        if (string.IsNullOrWhiteSpace(fieldKey))
            return;

        if (
            (
                string.Equals(fieldKey, "estimatedValue", StringComparison.OrdinalIgnoreCase)
                || string.Equals(fieldKey, "estimatedAmount", StringComparison.OrdinalIgnoreCase)
            )
            && decimal.TryParse(
                val,
                NumberStyles.Any,
                CultureInfo.InvariantCulture,
                out var parsedVal
            )
        )
        {
            lead.EstimatedValue = parsedVal;
        }
        else if (
            string.Equals(fieldKey, "currency", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(val)
        )
        {
            lead.Currency = val.Trim();
        }
        else if (
            (
                string.Equals(fieldKey, "source", StringComparison.OrdinalIgnoreCase)
                || string.Equals(fieldKey, "leadSourceChannel", StringComparison.OrdinalIgnoreCase)
            ) && !string.IsNullOrWhiteSpace(val)
        )
        {
            lead.Source = val.Trim();
        }
        else if (
            string.Equals(fieldKey, "qualificationNotes", StringComparison.OrdinalIgnoreCase)
            && val != null
        )
        {
            lead.QualificationNotes = val.Trim();
        }
        else if (
            string.Equals(fieldKey, "notes", StringComparison.OrdinalIgnoreCase)
            && val != null
        )
        {
            lead.Notes = val.Trim();
        }
    }

    private static async Task AddFollowUpTaskActivityAsync(
        CrmLead lead,
        CrmPipelineStage? targetStage,
        WorkflowEvaluationResult evalResult,
        WorkflowRuleSpec? rule,
        string stageLabel,
        Guid tenantId,
        Guid callerUserId,
        ICurrentUser currentUser,
        DateTime utcNow,
        ICrmSalesActivityRepository activityRepository,
        ICrmFollowUpTaskService? followUpTaskService,
        List<Func<CancellationToken, Task>>? postCommitActions,
        CancellationToken ct
    )
    {
        var taskSubject = $"Follow up on lead stage: {stageLabel}";
        var dueInDays = "2";
        if (rule?.Parameters != null)
        {
            if (
                rule.Parameters.TryGetValue("taskSubject", out var ts)
                && !string.IsNullOrWhiteSpace(ts)
            )
                taskSubject = ts;
            if (
                rule.Parameters.TryGetValue("dueInDays", out var dd)
                && !string.IsNullOrWhiteSpace(dd)
            )
                dueInDays = dd;
        }

        var activityBody = $"Auto-created workflow follow-up task (Due in {dueInDays} days)";
        await activityRepository.AddAsync(
            new CrmSalesActivity
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                LeadId = lead.Id,
                OpportunityId = lead.ConvertedOpportunityId,
                AccountId = lead.AccountId,
                CanonicalContactId = lead.VerifiedContactId ?? lead.OrganizationContactId ?? lead.PersonContactId,
                ActivityKind = SalesActivityKind.FollowUpLinked,
                Summary = taskSubject,
                BodyText = activityBody,
                MetadataJson = JsonSerializer.Serialize(
                    new
                    {
                        autoCreatedByWorkflow = true,
                        dueInDays,
                        targetStageKey = targetStage?.StageKey ?? lead.StageKey,
                        domainEventKey = evalResult.DomainEventToEmit,
                    }
                ),
                ContainsPii = false,
                ActorUserId = callerUserId,
                ActorDisplaySnapshot = currentUser.Username ?? "CRM Workflow Engine",
                OccurredAtUtc = utcNow,
                IsActive = true,
            },
            ct
        );

        if (followUpTaskService is not null)
        {
            var assigneeId = lead.OwnerUserId ?? callerUserId;
            var parsedDue = int.TryParse(dueInDays, out var dd) && dd > 0 ? dd : 2;
            var dueAtUtc = utcNow.AddDays(parsedDue);
            var leadId = lead.Id;
            var targetKey = targetStage?.StageKey ?? lead.StageKey ?? "updated";
            var taskKeyHash = CrmIdempotencyHelper.ComputeSha256(
                $"crm-wf-lead-task:{leadId:N}:{targetKey}:{taskSubject}"
            );
            Func<CancellationToken, Task> createWorkItem = postCt =>
                followUpTaskService.CreateFollowUpWorkItemAsync(
                    "crm.lead",
                    leadId,
                    taskSubject,
                    activityBody,
                    assigneeId,
                    dueAtUtc,
                    taskKeyHash,
                    taskKeyHash,
                    postCt
                );
            if (postCommitActions is not null)
            {
                postCommitActions.Add(createWorkItem);
            }
            else
            {
                await createWorkItem(ct);
            }
        }
    }

    private static async Task AddWebhookEventActivityAsync(
        CrmLead lead,
        CrmPipelineStage? targetStage,
        WorkflowEvaluationResult evalResult,
        string stageLabel,
        Guid tenantId,
        Guid callerUserId,
        ICurrentUser currentUser,
        DateTime utcNow,
        ICrmSalesActivityRepository activityRepository,
        CancellationToken ct
    )
    {
        await activityRepository.AddAsync(
            new CrmSalesActivity
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                LeadId = lead.Id,
                OpportunityId = lead.ConvertedOpportunityId,
                AccountId = lead.AccountId,
                CanonicalContactId = lead.VerifiedContactId ?? lead.OrganizationContactId ?? lead.PersonContactId,
                ActivityKind = SalesActivityKind.StageMoved,
                Summary = $"Workflow event emitted: {evalResult.DomainEventToEmit}",
                BodyText =
                    $"Dispatched domain event '{evalResult.DomainEventToEmit}' for stage '{stageLabel}'.",
                MetadataJson = JsonSerializer.Serialize(
                    new
                    {
                        webhookEventEmitted = true,
                        domainEventKey = evalResult.DomainEventToEmit,
                        targetStageKey = targetStage?.StageKey ?? lead.StageKey,
                    }
                ),
                ContainsPii = false,
                ActorUserId = callerUserId,
                ActorDisplaySnapshot = currentUser.Username ?? "CRM Workflow Engine",
                OccurredAtUtc = utcNow,
                IsActive = true,
            },
            ct
        );
    }
}
