using System.Text.Json;
using Core.Application.Common;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Stage exit gate validation and custom field evaluation for <see cref="MoveOpportunityStageCommandHandler"/>.
/// </summary>
public sealed partial class MoveOpportunityStageCommandHandler
{
    private static Error? ValidateStageExitGates(
        CrmOpportunity opportunity,
        List<CrmPipelineStage> stages,
        CrmPipelineStage? currentStage,
        CrmPipelineStage targetStage,
        bool hasConfiguredTransitions = false,
        bool hasDealContactRole = false
    )
    {
        var isTargetLost = string.Equals(targetStage.StatusCategory, "lost", StringComparison.OrdinalIgnoreCase);
        if (isTargetLost)
        {
            // Moving to lost / disqualified stage does not require verified party or forward traversed stage exit gates
            return null;
        }

        var requiresVerifiedParty = hasConfiguredTransitions
            ? targetStage.RequiresVerifiedParty()
            : targetStage.RequiresVerifiedParty(
                stages
                    .OrderBy(s => s.SortOrder)
                    .FirstOrDefault(s => s.RequiresVerifiedParty())
                    ?.SortOrder
            );

        if (requiresVerifiedParty && !opportunity.PartyId.HasValue)
        {
            return Error.Validation(
                "CRM_OPPORTUNITY_PARTY_REQUIRED",
                "A verified Customer Account or Contact must be linked before advancing to Proposal, closing Won, or requesting fulfillment."
            );
        }

        var isForwardToDone =
            hasConfiguredTransitions
            && currentStage != null
            && string.Equals(targetStage.StatusCategory, "done", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(currentStage.StatusCategory, "done", StringComparison.OrdinalIgnoreCase);

        if (currentStage != null && (targetStage.SortOrder > currentStage.SortOrder || isForwardToDone))
        {
            var traversedStages = hasConfiguredTransitions
                ? (!string.IsNullOrWhiteSpace(currentStage.RequiredExitFieldsJson)
                    ? new[] { currentStage }
                    : Array.Empty<CrmPipelineStage>())
                : stages
                    .Where(s =>
                        s.SortOrder >= currentStage.SortOrder
                        && s.SortOrder < targetStage.SortOrder
                        && !string.IsNullOrWhiteSpace(s.RequiredExitFieldsJson)
                    )
                    .OrderBy(s => s.SortOrder)
                    .ToArray();

            foreach (var traversedStage in traversedStages)
            {
                try
                {
                    var exitFields = JsonSerializer.Deserialize<List<string>>(
                        traversedStage.RequiredExitFieldsJson!
                    );
                    if (exitFields is { Count: > 0 })
                    {
                        foreach (var field in exitFields)
                        {
                            if (
                                string.Equals(field, "partyId", StringComparison.OrdinalIgnoreCase)
                                && !opportunity.PartyId.HasValue
                            )
                            {
                                return Error.Validation(
                                    "CRM_OPPORTUNITY_PARTY_REQUIRED",
                                    $"A verified Account or Contact must be linked before exiting stage '{traversedStage.LabelEn}'."
                                );
                            }

                            if (
                                string.Equals(
                                    field,
                                    "estimatedAmount",
                                    StringComparison.OrdinalIgnoreCase
                                )
                                && opportunity.EstimatedAmount <= 0m
                            )
                            {
                                return Error.Validation(
                                    "CRM_STAGE_EXIT_FIELD_REQUIRED",
                                    $"Estimated Deal Amount is required before exiting stage '{traversedStage.LabelEn}'."
                                );
                            }

                            if (
                                (
                                    string.Equals(
                                        field,
                                        "targetCloseDate",
                                        StringComparison.OrdinalIgnoreCase
                                    )
                                    || string.Equals(
                                        field,
                                        "expectedCloseDate",
                                        StringComparison.OrdinalIgnoreCase
                                    )
                                ) && !opportunity.TargetCloseDate.HasValue
                            )
                            {
                                return Error.Validation(
                                    "CRM_STAGE_EXIT_FIELD_REQUIRED",
                                    $"Target Close Date is required before exiting stage '{traversedStage.LabelEn}'."
                                );
                            }

                            if (
                                string.Equals(
                                    field,
                                    "accountId",
                                    StringComparison.OrdinalIgnoreCase
                                ) && !opportunity.AccountId.HasValue
                            )
                            {
                                return Error.Validation(
                                    "CRM_STAGE_EXIT_FIELD_REQUIRED",
                                    $"Customer Account is required before exiting stage '{traversedStage.LabelEn}'."
                                );
                            }

                            if (
                                string.Equals(
                                    field,
                                    "contactId",
                                    StringComparison.OrdinalIgnoreCase
                                )
                                && !IsCustomExitFieldPopulated(
                                    opportunity.ExitChecklistJson,
                                    "contactId"
                                )
                                && !hasDealContactRole
                            )
                            {
                                return Error.Validation(
                                    "CRM_STAGE_EXIT_FIELD_REQUIRED",
                                    $"Primary Contact is required before exiting stage '{traversedStage.LabelEn}'."
                                );
                            }

                            if (
                                string.Equals(
                                    field,
                                    "ownerUserId",
                                    StringComparison.OrdinalIgnoreCase
                                ) && (!opportunity.OwnerUserId.HasValue || opportunity.OwnerUserId.Value == Guid.Empty)
                            )
                            {
                                return Error.Validation(
                                    "CRM_STAGE_EXIT_FIELD_REQUIRED",
                                    $"Assigned Owner is required before exiting stage '{traversedStage.LabelEn}'."
                                );
                            }

                            if (
                                string.Equals(
                                    field,
                                    "discountPercent",
                                    StringComparison.OrdinalIgnoreCase
                                )
                                && !IsCustomExitFieldPopulated(
                                    opportunity.ExitChecklistJson,
                                    "discountPercent"
                                )
                            )
                            {
                                return Error.Validation(
                                    "CRM_STAGE_EXIT_FIELD_REQUIRED",
                                    $"Discount Percent is required before exiting stage '{traversedStage.LabelEn}'."
                                );
                            }

                            if (
                                string.Equals(
                                    field,
                                    "nextStepSummary",
                                    StringComparison.OrdinalIgnoreCase
                                )
                                && !IsCustomExitFieldPopulated(
                                    opportunity.ExitChecklistJson,
                                    "nextStepSummary"
                                )
                            )
                            {
                                return Error.Validation(
                                    "CRM_STAGE_EXIT_FIELD_REQUIRED",
                                    $"Next Step Summary is required before exiting stage '{traversedStage.LabelEn}'."
                                );
                            }

                            if (
                                string.Equals(
                                    field,
                                    "lossReason",
                                    StringComparison.OrdinalIgnoreCase
                                ) && string.IsNullOrWhiteSpace(opportunity.LossReasonCode)
                            )
                            {
                                return Error.Validation(
                                    "CRM_STAGE_EXIT_FIELD_REQUIRED",
                                    $"Loss Reason is required before exiting stage '{traversedStage.LabelEn}'."
                                );
                            }

                            if (
                                string.Equals(
                                    field,
                                    "primaryContactRole",
                                    StringComparison.OrdinalIgnoreCase
                                ) && string.IsNullOrWhiteSpace(opportunity.PrimaryContactRole)
                            )
                            {
                                return Error.Validation(
                                    "CRM_STAGE_EXIT_FIELD_REQUIRED",
                                    $"Primary Contact Role is required before exiting stage '{traversedStage.LabelEn}'."
                                );
                            }

                            if (
                                string.Equals(
                                    field,
                                    "solutionFitConfirmed",
                                    StringComparison.OrdinalIgnoreCase
                                ) && !opportunity.SolutionFitConfirmed
                            )
                            {
                                return Error.Validation(
                                    "CRM_STAGE_EXIT_FIELD_REQUIRED",
                                    $"Solution Fit Confirmed is required before exiting stage '{traversedStage.LabelEn}'."
                                );
                            }

                            if (
                                field.StartsWith("custom:", StringComparison.OrdinalIgnoreCase)
                                && !IsCustomExitFieldPopulated(opportunity.ExitChecklistJson, field)
                            )
                            {
                                return Error.Validation(
                                    "CRM_STAGE_EXIT_FIELD_REQUIRED",
                                    $"Required custom field '{field}' must be populated before exiting stage '{traversedStage.LabelEn}'."
                                );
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

    internal static bool IsCustomExitFieldPopulated(
        string? checklistOrCustomJson,
        string customFieldKey
    )
    {
        if (string.IsNullOrWhiteSpace(checklistOrCustomJson))
        {
            return false;
        }

        var bareKey = customFieldKey.StartsWith("custom:", StringComparison.OrdinalIgnoreCase)
            ? customFieldKey.Substring("custom:".Length)
            : customFieldKey;

        try
        {
            using var doc = JsonDocument.Parse(checklistOrCustomJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            static bool HasPopulatedProperty(JsonElement obj, string fullKey, string shortKey)
            {
                foreach (var prop in obj.EnumerateObject())
                {
                    if (
                        string.Equals(prop.Name, fullKey, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(prop.Name, shortKey, StringComparison.OrdinalIgnoreCase)
                    )
                    {
                        return prop.Value.ValueKind switch
                        {
                            JsonValueKind.String => !string.IsNullOrWhiteSpace(
                                prop.Value.GetString()
                            ),
                            JsonValueKind.True => true,
                            JsonValueKind.Number => true,
                            _ => false,
                        };
                    }
                }
                return false;
            }

            if (HasPopulatedProperty(doc.RootElement, customFieldKey, bareKey))
            {
                return true;
            }

            if (
                doc.RootElement.TryGetProperty("customFields", out var cfEl)
                && cfEl.ValueKind == JsonValueKind.Object
            )
            {
                return HasPopulatedProperty(cfEl, customFieldKey, bareKey);
            }
        }
        catch (JsonException)
        {
            return false;
        }

        return false;
    }
}
