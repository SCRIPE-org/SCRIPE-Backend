using System.Text.Json;
using Core.Application.Common;
using CRM.Application.Common;
using CRM.Application.DTOs.Opportunities;
using CRM.Application.DTOs.Workflows;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Activity timeline logging, idempotent replay, and payload hashing helpers for <see cref="MoveOpportunityStageCommandHandler"/>.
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
                        else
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
            }
        }

        if (checklistDict.Count > 0)
        {
            opportunity.ExitChecklistJson = JsonSerializer.Serialize(checklistDict);
        }
    }

    private async Task AppendStageMovedActivityIfEnabledAsync(
        CrmOpportunity opportunity,
        CrmPipelineStage targetStage,
        string fromStageKey,
        string fromStageLabelEn,
        OpportunityStageTransitionKind transitionKind,
        bool usedOverride,
        string? effectiveReason,
        MoveOpportunityStageCommand request,
        Guid tenantId,
        Guid callerUserId,
        DateTime utcNow,
        WorkflowEvaluationResult? evalResult,
        CancellationToken ct
    )
    {
        if (_activityRepository == null)
        {
            return;
        }

        var summary = $"Stage transitioned: {fromStageLabelEn} → {targetStage.LabelEn}";
        var bodyParts = new List<string>();
        if (!string.IsNullOrWhiteSpace(effectiveReason))
        {
            bodyParts.Add(effectiveReason);
        }
        if (!string.IsNullOrWhiteSpace(request.PrimaryContactRole))
        {
            bodyParts.Add($"Primary Contact Role: {request.PrimaryContactRole.Trim()}");
        }
        if (request.SolutionFitConfirmed == true)
        {
            bodyParts.Add("Solution Fit Confirmed: Yes");
        }

        var stageActivity = new CrmSalesActivity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            OpportunityId = opportunity.Id,
            AccountId = opportunity.AccountId,
            LeadId = opportunity.LeadId,
            PartyId = opportunity.PartyId,
            ActivityKind = SalesActivityKind.StageMoved,
            Summary = summary,
            BodyText = bodyParts.Count > 0 ? string.Join(" | ", bodyParts) : null,
            MetadataJson = JsonSerializer.Serialize(
                new
                {
                    fromStageKey,
                    toStageKey = targetStage.StageKey,
                    transitionKind = transitionKind.ToString(),
                    usedStageOverride = usedOverride,
                    primaryContactRole = opportunity.PrimaryContactRole,
                    solutionFitConfirmed = opportunity.SolutionFitConfirmed,
                    domainEventKey = evalResult?.DomainEventToEmit ?? "GenericEvent",
                    postActionsExecuted = evalResult?.PostActionsToExecute ?? Array.Empty<string>(),
                }
            ),
            ContainsPii = false,
            ActorUserId = callerUserId,
            ActorDisplaySnapshot = _currentUser.Username ?? "CRM User",
            OccurredAtUtc = utcNow,
            IsActive = true,
        };

        await _activityRepository.AddAsync(stageActivity, ct);
    }

    private async Task<Result<CrmOpportunityDto>> ReplayFromReceiptAsync(
        CrmIdempotencyReceipt existingReceipt,
        string payloadHash,
        Guid opportunityId,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct
    )
    {
        if (!CrmIdempotencyHelper.HashesMatch(existingReceipt.PayloadHash, payloadHash))
        {
            return CrmIdempotencyHelper.PayloadMismatchError();
        }

        var cached = await _opportunityRepository.GetByIdAsync(opportunityId, ct);
        if (cached == null || cached.IsDeleted || cached.TenantId != tenantId)
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        var canViewCached = await _visibilityPolicy.CanViewRecordAsync(
            cached,
            tenantId,
            callerUserId,
            Array.Empty<Guid>(),
            DateTime.UtcNow,
            CrmGrantEntityType.Opportunity,
            ct
        );

        if (!canViewCached)
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        await _idempotencyStore.UpdateReplayAsync(existingReceipt.Id, DateTime.UtcNow, ct);
        var replayRestricted = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.opportunities",
            ct
        );
        return CrmOpportunityDtoMapper.MapToDto(
            cached,
            replayRestricted,
            _idEncryption,
            isReplay: true
        );
    }

    private static string ComputePayloadHash(MoveOpportunityStageCommand request)
    {
        var canonical = new
        {
            request.OpportunityId,
            request.TargetStageKey,
            Reason = (request.Reason ?? request.StageTransitionNote)?.Trim(),
            PartyId = request.PartyId?.Trim(),
            AccountId = request.AccountId?.Trim(),
            request.EstimatedAmount,
            request.TargetCloseDate,
            PrimaryContactRole = request.PrimaryContactRole?.Trim(),
            request.SolutionFitConfirmed,
            CloseNotes = request.CloseNotes?.Trim(),
            LossReasonCode = request.LossReasonCode?.Trim(),
            CompetitorName = request.CompetitorName?.Trim(),
            request.ActualAmount,
            WinReasonCode = request.WinReasonCode?.Trim(),
            CustomFields = request.CustomFields != null
                ? request.CustomFields.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => $"{kv.Key}:{kv.Value}").ToArray()
                : null,
        };
        var json = JsonSerializer.Serialize(canonical);
        return CrmIdempotencyHelper.ComputeSha256(json);
    }
}
