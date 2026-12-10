using System.Text.Json;
using Core.Domain.Enums;
using CRM.Application.DTOs.Workflows;
using CRM.Application.Services;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Workflow post-action execution for <see cref="MoveOpportunityStageCommandHandler"/>.
/// </summary>
public sealed partial class MoveOpportunityStageCommandHandler
{
    private async Task ExecuteWorkflowPostActionsAsync(
        CrmOpportunity opportunity,
        CrmPipelineStage targetStage,
        WorkflowEvaluationResult? evalResult,
        Guid tenantId,
        Guid callerUserId,
        DateTime utcNow,
        CancellationToken ct
    )
    {
        if (evalResult is null)
        {
            return;
        }

        var checklistDict = new Dictionary<string, object?>();
        if (!string.IsNullOrWhiteSpace(opportunity.ExitChecklistJson))
        {
            try
            {
                var existing = JsonSerializer.Deserialize<Dictionary<string, object?>>(
                    opportunity.ExitChecklistJson
                );
                if (existing != null)
                {
                    foreach (var kv in existing)
                    {
                        checklistDict[kv.Key] = kv.Value;
                    }
                }
            }
            catch (JsonException)
            {
                // Ignore legacy JSON format
            }
        }

        if (
            !string.IsNullOrWhiteSpace(evalResult.DomainEventToEmit)
            && !string.Equals(
                evalResult.DomainEventToEmit,
                "GenericEvent",
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            checklistDict["lastDomainEventEmitted"] = evalResult.DomainEventToEmit;
        }

        if (evalResult.PostActionsToExecute is { Count: > 0 })
        {
            checklistDict["lastPostActionsExecuted"] = evalResult.PostActionsToExecute;
            var rules = evalResult.MatchedTransition?.Rules ?? Array.Empty<WorkflowRuleSpec>();

            foreach (var actionKey in evalResult.PostActionsToExecute)
            {
                var rule = rules.FirstOrDefault(r =>
                    string.Equals(r.RuleTypeKey, actionKey, StringComparison.OrdinalIgnoreCase)
                );
                if (
                    string.Equals(
                        actionKey,
                        "action.update_field",
                        StringComparison.OrdinalIgnoreCase
                    )
                    && rule?.Parameters != null
                )
                {
                    rule.Parameters.TryGetValue("fieldKey", out var fieldKey);
                    rule.Parameters.TryGetValue("value", out var val);
                    if (!string.IsNullOrWhiteSpace(fieldKey))
                    {
                        if (
                            string.Equals(
                                fieldKey,
                                "estimatedAmount",
                                StringComparison.OrdinalIgnoreCase
                            )
                            && decimal.TryParse(
                                val,
                                System.Globalization.NumberStyles.Any,
                                System.Globalization.CultureInfo.InvariantCulture,
                                out var parsedAmt
                            )
                        )
                        {
                            opportunity.EstimatedAmount = parsedAmt;
                        }
                        else if (
                            string.Equals(
                                fieldKey,
                                "primaryContactRole",
                                StringComparison.OrdinalIgnoreCase
                            )
                        )
                        {
                            opportunity.PrimaryContactRole = val;
                        }
                        else if (
                            string.Equals(
                                fieldKey,
                                "solutionFitConfirmed",
                                StringComparison.OrdinalIgnoreCase
                            )
                        )
                        {
                            opportunity.SolutionFitConfirmed = string.Equals(
                                val,
                                "true",
                                StringComparison.OrdinalIgnoreCase
                            );
                        }
                        else if (!ReservedWorkflowEvaluationKeys.Contains(fieldKey))
                        {
                            checklistDict[fieldKey] = val;
                        }
                    }
                }
                else if (
                    string.Equals(
                        actionKey,
                        "action.create_followup_task",
                        StringComparison.OrdinalIgnoreCase
                    )
                    && _activityRepository != null
                )
                {
                    string taskSubject = $"Follow up on stage transition: {targetStage.LabelEn}";
                    string dueInDays = "2";
                    if (rule?.Parameters != null)
                    {
                        if (
                            rule.Parameters.TryGetValue("taskSubject", out var ts)
                            && !string.IsNullOrWhiteSpace(ts)
                        )
                        {
                            taskSubject = ts;
                        }
                        if (
                            rule.Parameters.TryGetValue("dueInDays", out var dd)
                            && !string.IsNullOrWhiteSpace(dd)
                        )
                        {
                            dueInDays = dd;
                        }
                    }

                    var followUpActivity = new CrmSalesActivity
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        OpportunityId = opportunity.Id,
                        AccountId = opportunity.AccountId,
                        LeadId = opportunity.LeadId,
                        PartyId = opportunity.PartyId,
                        ActivityKind = SalesActivityKind.FollowUpLinked,
                        Summary = taskSubject,
                        BodyText =
                            $"Auto-created workflow follow-up task (Due in {dueInDays} days)",
                        MetadataJson = JsonSerializer.Serialize(
                            new
                            {
                                autoCreatedByWorkflow = true,
                                dueInDays,
                                targetStageKey = targetStage.StageKey,
                                domainEventKey = evalResult.DomainEventToEmit,
                            }
                        ),
                        ContainsPii = false,
                        ActorUserId = callerUserId,
                        ActorDisplaySnapshot = _currentUser.Username ?? "CRM Workflow Engine",
                        OccurredAtUtc = utcNow,
                        IsActive = true,
                    };
                    await _activityRepository.AddAsync(followUpActivity, ct);
                }
                else if (
                    string.Equals(
                        actionKey,
                        "action.assign_role_action",
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    await CrmWorkflowRoleActionExecutor.ExecuteOpportunityRoleActionAsync(
                        opportunity,
                        targetStage,
                        evalResult.MatchedTransition,
                        rule,
                        tenantId,
                        callerUserId,
                        _currentUser,
                        _idEncryption,
                        _activityRepository,
                        _settingsRepository,
                        _staffReader,
                        _teamMembershipReader,
                        _tenantUserLookupReader,
                        _notificationService,
                        ct
                    );
                }
            }
        }

        if (checklistDict.Count > 0)
        {
            opportunity.ExitChecklistJson = JsonSerializer.Serialize(checklistDict);
        }

        if (
            _notificationService is not null
            && opportunity.OwnerUserId.HasValue
            && opportunity.OwnerUserId.Value != Guid.Empty
            && opportunity.OwnerUserId.Value != callerUserId
        )
        {
            var actorLabel = _currentUser.Username ?? "A team member";
            var stageLabelEn = targetStage.LabelEn ?? targetStage.StageKey;
            var stageLabelAr = targetStage.LabelAr ?? stageLabelEn;
            var encryptedOppId = _idEncryption.Encrypt(opportunity.Id);
            await _notificationService.SendAsync(
                title: $"Deal Stage Updated: {opportunity.Title}",
                body: $"{actorLabel} moved \"{opportunity.Title}\" to stage {stageLabelEn}.",
                type: NotificationType.Info,
                target: NotificationTarget.User,
                userId: opportunity.OwnerUserId.Value,
                tenantId: tenantId,
                category: NotificationCategory.General,
                actionUrl: $"/crm/opportunities/{encryptedOppId}",
                ct: ct,
                idempotencyKey: $"crm:opp:stage:{opportunity.Id:N}:{targetStage.StageKey}:{utcNow.Ticks}",
                titleEn: $"Deal Stage Updated: {opportunity.Title}",
                titleAr: $"تم تحديث مرحلة الصفقة: {opportunity.Title}",
                bodyEn: $"{actorLabel} moved \"{opportunity.Title}\" to stage {stageLabelEn}.",
                bodyAr: $"قام {actorLabel} بنقل الصفقة \"{opportunity.Title}\" إلى مرحلة {stageLabelAr}."
            );
        }
    }
}
