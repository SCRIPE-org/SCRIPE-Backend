using System.Text.Json;
using Core.Application.Common;
using CRM.Application.Common;
using CRM.Application.Opportunities.DTOs;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Opportunities.Commands;

/// <summary>
/// Stage gate validation, workflow transition evaluation, replay, and activity logging helpers for <see cref="MoveOpportunityStageCommandHandler"/>.
/// </summary>
public sealed partial class MoveOpportunityStageCommandHandler
{
    private Error? ApplyAndSnapshotStageGateFields(CrmOpportunity opportunity, MoveOpportunityStageCommand request)
    {
        if (!string.IsNullOrWhiteSpace(request.PartyId))
        {
            var decParty = _idEncryption.TryDecrypt(request.PartyId);
            if (decParty.HasValue && decParty.Value != Guid.Empty)
            {
                opportunity.PartyId = decParty.Value;
            }
        }

        if (!string.IsNullOrWhiteSpace(request.AccountId))
        {
            var decAcc = _idEncryption.TryDecrypt(request.AccountId);
            if (decAcc.HasValue && decAcc.Value != Guid.Empty)
            {
                opportunity.AccountId = decAcc.Value;
            }
        }

        if (request.EstimatedAmount.HasValue)
        {
            if (request.EstimatedAmount.Value < 0m)
            {
                return Error.Validation("CRM_VALIDATION_FAILED", "Estimated amount cannot be negative.");
            }

            opportunity.EstimatedAmount = request.EstimatedAmount.Value;
        }

        if (request.TargetCloseDate.HasValue)
        {
            opportunity.TargetCloseDate = request.TargetCloseDate.Value;
        }

        if (!string.IsNullOrWhiteSpace(request.PrimaryContactRole))
        {
            opportunity.PrimaryContactRole = request.PrimaryContactRole.Trim();
        }

        if (request.SolutionFitConfirmed.HasValue)
        {
            opportunity.SolutionFitConfirmed = request.SolutionFitConfirmed.Value;
        }

        var checklistDict = new Dictionary<string, object?>();
        if (!string.IsNullOrWhiteSpace(opportunity.ExitChecklistJson))
        {
            try
            {
                var existingDict = JsonSerializer.Deserialize<Dictionary<string, object?>>(opportunity.ExitChecklistJson);
                if (existingDict != null)
                {
                    foreach (var kv in existingDict)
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

        if (!string.IsNullOrWhiteSpace(opportunity.PrimaryContactRole))
        {
            checklistDict["primaryContactRole"] = opportunity.PrimaryContactRole;
        }

        if (opportunity.SolutionFitConfirmed)
        {
            checklistDict["solutionFitConfirmed"] = true;
        }

        if (opportunity.PartyId.HasValue)
        {
            checklistDict["partyLinked"] = true;
        }

        if (checklistDict.Count > 0)
        {
            opportunity.ExitChecklistJson = JsonSerializer.Serialize(checklistDict);
        }

        return null;
    }

    private static Error? ValidateStageExitGates(
        CrmOpportunity opportunity,
        List<CrmPipelineStage> stages,
        CrmPipelineStage? currentStage,
        CrmPipelineStage targetStage)
    {
        var proposalStage = stages.FirstOrDefault(s => s.StageKey == "default.proposal");
        if (proposalStage != null && targetStage.SortOrder >= proposalStage.SortOrder && !opportunity.PartyId.HasValue)
        {
            return Error.Validation(
                "CRM_OPPORTUNITY_PARTY_REQUIRED",
                "A verified Customer Account or Contact must be linked before advancing to Proposal, closing Won, or requesting fulfillment.");
        }

        if (currentStage != null && targetStage.SortOrder > currentStage.SortOrder)
        {
            var traversedStages = stages
                .Where(s => s.SortOrder >= currentStage.SortOrder &&
                            s.SortOrder < targetStage.SortOrder &&
                            !string.IsNullOrWhiteSpace(s.RequiredExitFieldsJson))
                .OrderBy(s => s.SortOrder);

            foreach (var traversedStage in traversedStages)
            {
                try
                {
                    var exitFields = JsonSerializer.Deserialize<List<string>>(traversedStage.RequiredExitFieldsJson!);
                    if (exitFields is { Count: > 0 })
                    {
                        foreach (var field in exitFields)
                        {
                            if (string.Equals(field, "partyId", StringComparison.OrdinalIgnoreCase) && !opportunity.PartyId.HasValue)
                            {
                                return Error.Validation("CRM_OPPORTUNITY_PARTY_REQUIRED", $"A verified Account or Contact must be linked before exiting stage '{traversedStage.LabelEn}'.");
                            }

                            if (string.Equals(field, "estimatedAmount", StringComparison.OrdinalIgnoreCase) && opportunity.EstimatedAmount <= 0m)
                            {
                                return Error.Validation("CRM_STAGE_EXIT_FIELD_REQUIRED", $"Estimated Deal Amount is required before exiting stage '{traversedStage.LabelEn}'.");
                            }

                            if (string.Equals(field, "targetCloseDate", StringComparison.OrdinalIgnoreCase) && !opportunity.TargetCloseDate.HasValue)
                            {
                                return Error.Validation("CRM_STAGE_EXIT_FIELD_REQUIRED", $"Target Close Date is required before exiting stage '{traversedStage.LabelEn}'.");
                            }

                            if (string.Equals(field, "primaryContactRole", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(opportunity.PrimaryContactRole))
                            {
                                return Error.Validation("CRM_STAGE_EXIT_FIELD_REQUIRED", $"Primary Contact Role is required before exiting stage '{traversedStage.LabelEn}'.");
                            }

                            if (string.Equals(field, "solutionFitConfirmed", StringComparison.OrdinalIgnoreCase) && !opportunity.SolutionFitConfirmed)
                            {
                                return Error.Validation("CRM_STAGE_EXIT_FIELD_REQUIRED", $"Solution Fit Confirmed is required before exiting stage '{traversedStage.LabelEn}'.");
                            }
                        }
                    }
                }
                catch (JsonException)
                {
                    // Ignore malformed JSON in legacy stage rows
                }
            }
        }

        return null;
    }

    private (Error? Error, OpportunityStageTransitionKind Kind, bool UsedOverride) EvaluateStageTransitionAuthorization(
        CrmOpportunity opportunity,
        CrmPipeline pipeline,
        List<CrmPipelineStage> stages,
        CrmPipelineStage? currentStage,
        CrmPipelineStage targetStage,
        string fromStageKey,
        string? effectiveReason)
    {
        var idxCurrent = currentStage != null ? stages.IndexOf(currentStage) : 0;
        var idxTarget = stages.IndexOf(targetStage);
        var isAdjacentForward = idxTarget == idxCurrent + 1;

        if (TryMatchConfiguredWorkflowTransition(
            pipeline.TransitionsJson,
            fromStageKey,
            targetStage.StageKey,
            out var requiredPerm,
            out var promptComment,
            out var isLocked,
            out var catalogRuleKeys))
        {
            if (isLocked && !_currentUser.IsSystemProtectedAdmin && !_currentUser.HasPermission("crm.opportunities.stage.override"))
            {
                return (Error.Forbidden("CRM_WORKFLOW_TRANSITION_LOCKED", "This workflow transition is locked and requires override authorization."), default, false);
            }

            if (!string.IsNullOrWhiteSpace(requiredPerm) &&
                !_currentUser.IsSystemProtectedAdmin &&
                !_currentUser.HasPermission(requiredPerm))
            {
                return (Error.Forbidden("CRM_STAGE_OVERRIDE_FORBIDDEN", $"Transition requires permission '{requiredPerm}'."), default, false);
            }

            foreach (var ruleKey in catalogRuleKeys)
            {
                if (string.Equals(ruleKey, "restrict.api_only", StringComparison.OrdinalIgnoreCase) && !_currentUser.IsSystemProtectedAdmin)
                {
                    return (Error.Forbidden("CRM_WORKFLOW_TRANSITION_RESTRICTED", "Transition is restricted to automated system or API triggers."), default, false);
                }

                if (string.Equals(ruleKey, "input.require_reason_and_note", StringComparison.OrdinalIgnoreCase))
                {
                    promptComment = true;
                }

                if (string.Equals(ruleKey, "validate.verified_party", StringComparison.OrdinalIgnoreCase) && !opportunity.PartyId.HasValue)
                {
                    return (Error.Validation("CRM_OPPORTUNITY_PARTY_REQUIRED", "Workflow rule requires a verified Customer Account or Contact before transitioning."), default, false);
                }

                if (string.Equals(ruleKey, "validate.financial_forecast", StringComparison.OrdinalIgnoreCase) &&
                    (opportunity.EstimatedAmount <= 0m || !opportunity.TargetCloseDate.HasValue))
                {
                    return (Error.Validation("CRM_STAGE_EXIT_FIELD_REQUIRED", "Workflow rule requires a positive Estimated Amount and Target Close Date."), default, false);
                }

                if (string.Equals(ruleKey, "validate.buying_committee_role", StringComparison.OrdinalIgnoreCase) &&
                    string.IsNullOrWhiteSpace(opportunity.PrimaryContactRole))
                {
                    return (Error.Validation("CRM_STAGE_EXIT_FIELD_REQUIRED", "Workflow rule requires a Buying Committee Primary Contact Role."), default, false);
                }
            }

            if (promptComment && (string.IsNullOrWhiteSpace(effectiveReason) || effectiveReason.Length < 5))
            {
                return (Error.Validation("CRM_OVERRIDE_REASON_REQUIRED", "An audited reason of at least 5 characters is required for this workflow transition."), default, false);
            }

            var configuredKind = isAdjacentForward
                ? OpportunityStageTransitionKind.AdjacentForward
                : idxTarget > idxCurrent
                    ? OpportunityStageTransitionKind.OverrideSkipForward
                    : OpportunityStageTransitionKind.OverrideBackward;

            return (null, configuredKind, !isAdjacentForward || isLocked);
        }

        if (isAdjacentForward)
        {
            return (null, OpportunityStageTransitionKind.AdjacentForward, false);
        }

        if (!_currentUser.IsSystemProtectedAdmin && !_currentUser.HasPermission("crm.opportunities.stage.override"))
        {
            return (Error.Forbidden("CRM_STAGE_OVERRIDE_FORBIDDEN", "Skipping or moving stages backward requires the 'crm.opportunities.stage.override' permission."), default, false);
        }

        if (string.IsNullOrWhiteSpace(effectiveReason) || effectiveReason.Length < 5)
        {
            return (Error.Validation("CRM_OVERRIDE_REASON_REQUIRED", "An audited reason of at least 5 characters is required for stage overrides."), default, false);
        }

        var overrideKind = idxTarget > idxCurrent
            ? OpportunityStageTransitionKind.OverrideSkipForward
            : OpportunityStageTransitionKind.OverrideBackward;

        return (null, overrideKind, true);
    }
}

