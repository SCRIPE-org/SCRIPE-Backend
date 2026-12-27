using System.Text.Json;
using Core.Application.Common;
using CRM.Application.Common;
using CRM.Domain.Entities;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Scalar field validation and exit checklist JSON persistence for <see cref="OpportunityStageGateInputApplier"/>.
/// </summary>
internal static partial class OpportunityStageGateInputApplier
{
    private static Error? ApplyScalarOpportunityFields(
        CrmOpportunity opportunity,
        MoveOpportunityStageCommand request
    )
    {
        if (
            request.DiscountPercent.HasValue
            && (request.DiscountPercent.Value < 0m || request.DiscountPercent.Value > 100m)
        )
            return Error.Validation(
                "CRM_INVALID_DISCOUNT_PERCENT",
                "Discount percent must be between 0 and 100."
            );

        if (request.NextStepSummary != null && request.NextStepSummary.Trim().Length > 500)
            return Error.Validation(
                "CRM_VALIDATION_FAILED",
                "Next step summary cannot exceed 500 characters."
            );

        if (request.ActualAmount.HasValue && request.ActualAmount.Value > 0)
            opportunity.EstimatedAmount = request.ActualAmount.Value;
        else if (request.EstimatedAmount.HasValue)
        {
            if (request.EstimatedAmount.Value < 0m)
                return Error.Validation(
                    "CRM_VALIDATION_FAILED",
                    "Estimated amount cannot be negative."
                );
            opportunity.EstimatedAmount = request.EstimatedAmount.Value;
        }

        if (request.TargetCloseDate.HasValue)
        {
            if (request.TargetCloseDate.Value.Year <= 1900)
                return Error.Validation("CRM_VALIDATION_FAILED", "Target close date is invalid.");
            opportunity.TargetCloseDate = request.TargetCloseDate.Value;
        }

        if (!string.IsNullOrWhiteSpace(request.PrimaryContactRole))
            opportunity.PrimaryContactRole = request.PrimaryContactRole.Trim();
        if (request.SolutionFitConfirmed.HasValue)
            opportunity.SolutionFitConfirmed = request.SolutionFitConfirmed.Value;
        if (!string.IsNullOrWhiteSpace(request.CloseNotes))
            opportunity.CloseNotes = request.CloseNotes.Trim();
        if (!string.IsNullOrWhiteSpace(request.LossReasonCode))
            opportunity.LossReasonCode = request.LossReasonCode.Trim();
        if (!string.IsNullOrWhiteSpace(request.CompetitorName))
            opportunity.CompetitorName = request.CompetitorName.Trim();

        return null;
    }

    private static void UpdateExitChecklistJson(
        CrmOpportunity opportunity,
        MoveOpportunityStageCommand request,
        Guid? resolvedContactIdToSnapshot,
        HashSet<string> reservedWorkflowKeys
    )
    {
        var checklistDict = new Dictionary<string, object?>();
        if (!string.IsNullOrWhiteSpace(opportunity.ExitChecklistJson))
        {
            try
            {
                var existingDict = JsonSerializer.Deserialize<Dictionary<string, object?>>(
                    opportunity.ExitChecklistJson
                );
                if (existingDict != null)
                {
                    foreach (var kv in existingDict)
                        checklistDict[kv.Key] = kv.Value;
                }
            }
            catch (JsonException)
            { /* Ignore legacy JSON format */
            }
        }

        if (!string.IsNullOrWhiteSpace(opportunity.PrimaryContactRole))
            checklistDict["primaryContactRole"] = opportunity.PrimaryContactRole;
        if (opportunity.SolutionFitConfirmed)
            checklistDict["solutionFitConfirmed"] = true;
        else if (request.SolutionFitConfirmed == false)
            checklistDict.Remove("solutionFitConfirmed");
        if (opportunity.CanonicalContactId.HasValue)
            checklistDict["contactLinked"] = true;
        if (resolvedContactIdToSnapshot.HasValue)
            checklistDict["contactId"] = resolvedContactIdToSnapshot.Value.ToString();
        if (request.DiscountPercent.HasValue)
            checklistDict["discountPercent"] = request.DiscountPercent.Value;

        if (request.NextStepSummary != null)
        {
            var trimmedNextStep = request.NextStepSummary.Trim();
            if (trimmedNextStep.Length > 0)
                checklistDict["nextStepSummary"] = trimmedNextStep;
            else
                checklistDict.Remove("nextStepSummary");
        }

        if (request.CustomFields is { Count: > 0 })
        {
            var customMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (
                checklistDict.TryGetValue("customFields", out var existingCustomObj)
                && existingCustomObj is JsonElement existingCustomEl
                && existingCustomEl.ValueKind == JsonValueKind.Object
            )
            {
                foreach (var prop in existingCustomEl.EnumerateObject())
                    customMap[prop.Name] = prop.Value.ToString();
            }

            foreach (var kv in request.CustomFields)
            {
                if (string.IsNullOrWhiteSpace(kv.Key))
                    continue;
                var trimmedKey = kv.Key.Trim();
                var rawCustomKey = trimmedKey.StartsWith(
                    "custom:",
                    StringComparison.OrdinalIgnoreCase
                )
                    ? trimmedKey["custom:".Length..].Trim()
                    : trimmedKey;

                if (
                    string.IsNullOrWhiteSpace(rawCustomKey)
                    || reservedWorkflowKeys.Contains(rawCustomKey)
                    || PermittedExitFieldKeys.All.Contains(rawCustomKey)
                )
                    continue;

                customMap[rawCustomKey] = kv.Value ?? string.Empty;
            }

            if (customMap.Count > 0)
                checklistDict["customFields"] = customMap;
        }

        if (checklistDict.Count > 0)
            opportunity.ExitChecklistJson = JsonSerializer.Serialize(checklistDict);
    }
}
