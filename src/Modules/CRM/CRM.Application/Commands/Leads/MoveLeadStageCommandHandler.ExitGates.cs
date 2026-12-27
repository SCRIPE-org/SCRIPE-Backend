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
        IReadOnlyDictionary<string, string>? customFields,
        string? nextStepSummary = null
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
                    (
                        string.Equals(field, "leadSource", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(
                            field,
                            "leadSourceChannel",
                            StringComparison.OrdinalIgnoreCase
                        )
                    ) && string.IsNullOrWhiteSpace(lead.Source)
                )
                {
                    return Error.Validation(
                        "CRM_STAGE_EXIT_FIELD_REQUIRED",
                        $"Lead Source is required before exiting stage '{currentStage.LabelEn}'."
                    );
                }

                if (
                    string.Equals(field, "contactId", StringComparison.OrdinalIgnoreCase)
                    && !lead.PersonContactId.HasValue
                    && !lead.ConvertedContactId.HasValue
                )
                {
                    return Error.Validation(
                        "CRM_STAGE_EXIT_FIELD_REQUIRED",
                        $"Primary Contact is required before exiting stage '{currentStage.LabelEn}'."
                    );
                }

                if (
                    string.Equals(field, "accountId", StringComparison.OrdinalIgnoreCase)
                    && !lead.AccountId.HasValue
                )
                {
                    return Error.Validation(
                        "CRM_STAGE_EXIT_FIELD_REQUIRED",
                        $"Customer Account is required before exiting stage '{currentStage.LabelEn}'."
                    );
                }

                if (
                    string.Equals(field, "ownerUserId", StringComparison.OrdinalIgnoreCase)
                    && (!lead.OwnerUserId.HasValue || lead.OwnerUserId.Value == Guid.Empty)
                )
                {
                    return Error.Validation(
                        "CRM_STAGE_EXIT_FIELD_REQUIRED",
                        $"Assigned Owner is required before exiting stage '{currentStage.LabelEn}'."
                    );
                }

                if (
                    string.Equals(field, "nextStepSummary", StringComparison.OrdinalIgnoreCase)
                    && string.IsNullOrWhiteSpace(nextStepSummary)
                    && string.IsNullOrWhiteSpace(lead.QualificationNotes)
                )
                {
                    return Error.Validation(
                        "CRM_STAGE_EXIT_FIELD_REQUIRED",
                        $"Next Step Summary is required before exiting stage '{currentStage.LabelEn}'."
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
                        ) || string.Equals(field, "canonicalContactId", StringComparison.OrdinalIgnoreCase)
                    )
                    && !lead.VerifiedContactId.HasValue
                    && !lead.OrganizationContactId.HasValue
                    && !lead.PersonContactId.HasValue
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

    private static readonly HashSet<string> ReservedWorkflowEvaluationKeys = new(
        StringComparer.OrdinalIgnoreCase
    )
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
        "prototype",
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
            ["leadSourceChannel"] = lead.Source,
            ["leadBantNotes"] = !string.IsNullOrWhiteSpace(lead.QualificationNotes)
                ? lead.QualificationNotes
                : lead.Notes,
            ["qualificationNotes"] = !string.IsNullOrWhiteSpace(lead.QualificationNotes)
                ? lead.QualificationNotes
                : lead.Notes,
            ["canonicalContactId"] = (
                lead.VerifiedContactId ?? lead.OrganizationContactId ?? lead.PersonContactId
            )?.ToString(),
            ["accountId"] = lead.AccountId?.ToString(),
            ["contactId"] = (lead.PersonContactId ?? lead.ConvertedContactId)?.ToString(),
            ["ownerUserId"] = lead.OwnerUserId?.ToString(),
            ["nextStepSummary"] = lead.QualificationNotes,
            ["leadAccountOrContact"] = (
                lead.VerifiedContactId
                ?? lead.OrganizationContactId
                ?? lead.PersonContactId
                ?? lead.AccountId
            )?.ToString(),
            ["disqualificationReasonCode"] = lead.DisqualificationReasonCode,
        };
        if (customFields is { Count: > 0 })
        {
            var protectedKeys = new HashSet<string>(
                ReservedWorkflowEvaluationKeys,
                StringComparer.OrdinalIgnoreCase
            );
            foreach (var k in recordFields.Keys)
            {
                protectedKeys.Add(k);
            }
            foreach (var k in CRM.Application.Common.PermittedExitFieldKeys.All)
            {
                protectedKeys.Add(k);
            }

            foreach (var kv in customFields)
            {
                if (string.IsNullOrWhiteSpace(kv.Key))
                {
                    continue;
                }

                var trimmedKey = kv.Key.Trim();
                var bareKey = trimmedKey.StartsWith("custom:", StringComparison.OrdinalIgnoreCase)
                    ? trimmedKey["custom:".Length..].Trim()
                    : trimmedKey;

                if (string.IsNullOrWhiteSpace(bareKey) || protectedKeys.Contains(bareKey))
                {
                    continue;
                }

                recordFields[$"custom:{bareKey}"] = kv.Value;
                recordFields[bareKey] = kv.Value;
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
