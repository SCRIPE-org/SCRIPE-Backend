using System.Text.Json;
using Core.Application.Common;
using CRM.Application.Commands.Opportunities;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Represents MoveLeadStageCommandHandler in the CRM module.
/// </summary>
public sealed partial class MoveLeadStageCommandHandler
{
    private static Error? ValidateLeadExitGates(
        CrmLead lead,
        CrmPipelineStage currentStage,
        IReadOnlyDictionary<string, string>? customFields
    )
    {
        if (string.IsNullOrWhiteSpace(currentStage.RequiredExitFieldsJson))
        {
            return null;
        }

        try
        {
            var exitFields = JsonSerializer.Deserialize<List<string>>(
                currentStage.RequiredExitFieldsJson
            );
            if (exitFields is null || exitFields.Count == 0)
            {
                return null;
            }

            foreach (var field in exitFields)
            {
                if (
                    string.Equals(field, "leadPhoneOrEmail", StringComparison.OrdinalIgnoreCase)
                    && string.IsNullOrWhiteSpace(lead.Email)
                    && string.IsNullOrWhiteSpace(lead.Phone)
                )
                {
                    return Error.Validation(
                        "CRM_STAGE_EXIT_FIELD_REQUIRED",
                        $"Phone or Email is required before exiting stage '{currentStage.LabelEn}'."
                    );
                }

                if (
                    string.Equals(field, "leadSource", StringComparison.OrdinalIgnoreCase)
                    && string.IsNullOrWhiteSpace(lead.Source)
                )
                {
                    return Error.Validation(
                        "CRM_STAGE_EXIT_FIELD_REQUIRED",
                        $"Lead Source is required before exiting stage '{currentStage.LabelEn}'."
                    );
                }

                if (
                    (
                        string.Equals(field, "leadBantNotes", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(
                            field,
                            "qualificationNotes",
                            StringComparison.OrdinalIgnoreCase
                        )
                    )
                    && string.IsNullOrWhiteSpace(lead.QualificationNotes)
                    && string.IsNullOrWhiteSpace(lead.Notes)
                )
                {
                    return Error.Validation(
                        "CRM_STAGE_EXIT_FIELD_REQUIRED",
                        $"Qualification / BANT Notes are required before exiting stage '{currentStage.LabelEn}'."
                    );
                }

                if (
                    (
                        string.Equals(
                            field,
                            "leadAccountOrContact",
                            StringComparison.OrdinalIgnoreCase
                        ) || string.Equals(field, "partyId", StringComparison.OrdinalIgnoreCase)
                    )
                    && !lead.VerifiedPartyId.HasValue
                    && !lead.OrganizationPartyId.HasValue
                    && !lead.PersonPartyId.HasValue
                    && !lead.AccountId.HasValue
                )
                {
                    return Error.Validation(
                        "CRM_STAGE_EXIT_FIELD_REQUIRED",
                        $"A verified Account or Contact is required before exiting stage '{currentStage.LabelEn}'."
                    );
                }

                if (field.StartsWith("custom:", StringComparison.OrdinalIgnoreCase))
                {
                    var bare = field.Substring("custom:".Length);
                    var hasInRequest =
                        customFields != null
                        && (
                            (
                                customFields.TryGetValue(field, out var v1)
                                && !string.IsNullOrWhiteSpace(v1)
                            )
                            || (
                                customFields.TryGetValue(bare, out var v2)
                                && !string.IsNullOrWhiteSpace(v2)
                            )
                        );
                    if (
                        !hasInRequest
                        && !MoveOpportunityStageCommandHandler.IsCustomExitFieldPopulated(
                            lead.Notes,
                            field
                        )
                    )
                    {
                        return Error.Validation(
                            "CRM_STAGE_EXIT_FIELD_REQUIRED",
                            $"Required custom field '{field}' must be populated before exiting stage '{currentStage.LabelEn}'."
                        );
                    }
                }
            }
        }
        catch (JsonException)
        {
            // Ignore malformed JSON
        }

        return null;
    }

    private static readonly HashSet<string> ReservedWorkflowEvaluationKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "userRoles",
        "approvedByRoles",
        "visitedStageKeys",
        "hasManagerApproval",
        "allActivitiesCompleted",
        "hasOpenSubtasks",
        "hasActiveQuote",
        "actorUserId",
        "lastTransitionActorUserId",
        "__proto__",
        "constructor",
        "prototype"
    };

    private static Dictionary<string, string?> BuildLeadRecordFields(
        CrmLead lead,
        IReadOnlyDictionary<string, string>? customFields
    )
    {
        var recordFields = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["leadPhoneOrEmail"] = !string.IsNullOrWhiteSpace(lead.Email) ? lead.Email : lead.Phone,
            ["leadSource"] = lead.Source,
            ["leadBantNotes"] = !string.IsNullOrWhiteSpace(lead.QualificationNotes)
                ? lead.QualificationNotes
                : lead.Notes,
            ["qualificationNotes"] = !string.IsNullOrWhiteSpace(lead.QualificationNotes)
                ? lead.QualificationNotes
                : lead.Notes,
            ["partyId"] = (lead.VerifiedPartyId ?? lead.OrganizationPartyId ?? lead.PersonPartyId)?.ToString(),
            ["accountId"] = lead.AccountId?.ToString(),
            ["disqualificationReasonCode"] = lead.DisqualificationReasonCode,
        };
        if (customFields is { Count: > 0 })
        {
            foreach (var kv in customFields)
            {
                if (!string.IsNullOrWhiteSpace(kv.Key) && !ReservedWorkflowEvaluationKeys.Contains(kv.Key.Trim()))
                {
                    recordFields[kv.Key.Trim()] = kv.Value;
                    if (!kv.Key.StartsWith("custom:", StringComparison.OrdinalIgnoreCase))
                    {
                        recordFields[$"custom:{kv.Key.Trim()}"] = kv.Value;
                    }
                }
            }
        }
        return recordFields;
    }

    private static string MapStatusToStageKey(LeadStatus status) =>
        status switch
        {
            LeadStatus.New => "lead.new",
            LeadStatus.Working => "lead.working",
            LeadStatus.Qualified => "lead.qualified",
            LeadStatus.Converted => "lead.converted",
            LeadStatus.Disqualified => "lead.disqualified",
            _ => "lead.new",
        };
}
