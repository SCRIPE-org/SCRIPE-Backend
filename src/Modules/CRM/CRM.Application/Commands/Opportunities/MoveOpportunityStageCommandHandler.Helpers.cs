using System.Text.Json;
using Core.Application.Common;
using CRM.Application.Common;
using CRM.Application.DTOs.Opportunities;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Stage gate validation, workflow transition evaluation, replay, and activity logging helpers for <see cref="MoveOpportunityStageCommandHandler"/>.
/// </summary>
public sealed partial class MoveOpportunityStageCommandHandler
{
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

    private static CrmPipelineStage? ResolveTargetStage(
        List<CrmPipelineStage> stages,
        string targetStageKey
    )
    {
        if (string.IsNullOrWhiteSpace(targetStageKey))
        {
            return null;
        }

        var trimmed = targetStageKey.Trim();
        var direct = stages.FirstOrDefault(s =>
            string.Equals(s.StageKey, trimmed, StringComparison.OrdinalIgnoreCase)
        );
        if (direct != null)
        {
            return direct;
        }

        if (
            string.Equals(trimmed, "terminal-won", StringComparison.OrdinalIgnoreCase)
            || trimmed.EndsWith(".closed_won", StringComparison.OrdinalIgnoreCase)
        )
        {
            return stages.FirstOrDefault(s =>
                string.Equals(s.StatusCategory, "done", StringComparison.OrdinalIgnoreCase)
                || string.Equals(s.StageKey, "default.closed_won", StringComparison.OrdinalIgnoreCase)
            );
        }

        if (
            string.Equals(trimmed, "terminal-lost", StringComparison.OrdinalIgnoreCase)
            || trimmed.EndsWith(".closed_lost", StringComparison.OrdinalIgnoreCase)
        )
        {
            return stages.FirstOrDefault(s =>
                string.Equals(s.StatusCategory, "lost", StringComparison.OrdinalIgnoreCase)
                || string.Equals(s.StageKey, "default.closed_lost", StringComparison.OrdinalIgnoreCase)
            );
        }

        return null;
    }

    private async Task<Error?> ApplyAndSnapshotStageGateFieldsAsync(
        CrmOpportunity opportunity,
        MoveOpportunityStageCommand request,
        Guid tenantId,
        CancellationToken ct
    )
    {
        if (!string.IsNullOrWhiteSpace(request.AccountId))
        {
            var decAcc = _idEncryption.TryDecrypt(request.AccountId);
            Guid? accGuid = (decAcc.HasValue && decAcc.Value != Guid.Empty)
                ? decAcc.Value
                : (Guid.TryParse(request.AccountId, out var gAcc) ? gAcc : null);

            if (accGuid.HasValue)
            {
                if (_accountPartyRefRepository != null)
                {
                    var accountRef = await _accountPartyRefRepository.GetByIdAsync(accGuid.Value, ct);
                    if (accountRef is null || accountRef.TenantId != tenantId)
                    {
                        return Error.Validation(
                            "CRM_ACCOUNT_INVALID",
                            "The specified account was not found in the current tenant."
                        );
                    }
                    if (!opportunity.PartyId.HasValue && accountRef.PartyId != Guid.Empty)
                    {
                        opportunity.PartyId = accountRef.PartyId;
                    }
                }
                opportunity.AccountId = accGuid.Value;
            }
        }

        if (!string.IsNullOrWhiteSpace(request.PartyId))
        {
            var decParty = _idEncryption.TryDecrypt(request.PartyId);
            Guid? partyGuid = (decParty.HasValue && decParty.Value != Guid.Empty)
                ? decParty.Value
                : (Guid.TryParse(request.PartyId, out var gParty) ? gParty : null);

            if (partyGuid.HasValue)
            {
                if (_partyReadService != null)
                {
                    var partySummary = await _partyReadService.GetPartySummaryAsync(partyGuid.Value, ct);
                    if (partySummary is null)
                    {
                        return Error.Validation(
                            "CRM_PARTY_INVALID",
                            "The specified party was not found in the current tenant."
                        );
                    }
                }
                opportunity.PartyId = partyGuid.Value;
            }
        }
        if (request.ActualAmount.HasValue && request.ActualAmount.Value > 0)
        {
            opportunity.EstimatedAmount = request.ActualAmount.Value;
        }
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
            opportunity.TargetCloseDate = request.TargetCloseDate.Value;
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

        if (request.CustomFields is { Count: > 0 })
        {
            foreach (var kv in request.CustomFields)
            {
                if (!string.IsNullOrWhiteSpace(kv.Key) && !ReservedWorkflowEvaluationKeys.Contains(kv.Key.Trim()))
                {
                    checklistDict[kv.Key.Trim()] = kv.Value;
                }
            }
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
        CrmPipelineStage targetStage
    )
    {
        var isTargetLost = string.Equals(targetStage.StatusCategory, "lost", StringComparison.OrdinalIgnoreCase);
        if (isTargetLost)
        {
            // Moving to lost / disqualified stage does not require verified party or forward traversed stage exit gates
            return null;
        }

        var partyGateStage = stages
            .OrderBy(s => s.SortOrder)
            .FirstOrDefault(s => s.RequiresVerifiedParty());

        if (
            targetStage.RequiresVerifiedParty(partyGateStage?.SortOrder)
            && !opportunity.PartyId.HasValue
        )
        {
            return Error.Validation(
                "CRM_OPPORTUNITY_PARTY_REQUIRED",
                "A verified Customer Account or Contact must be linked before advancing to Proposal, closing Won, or requesting fulfillment."
            );
        }

        if (currentStage != null && targetStage.SortOrder > currentStage.SortOrder)
        {
            var traversedStages = stages
                .Where(s =>
                    s.SortOrder >= currentStage.SortOrder
                    && s.SortOrder < targetStage.SortOrder
                    && !string.IsNullOrWhiteSpace(s.RequiredExitFieldsJson)
                )
                .OrderBy(s => s.SortOrder);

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
                                string.Equals(
                                    field,
                                    "targetCloseDate",
                                    StringComparison.OrdinalIgnoreCase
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

    internal static Dictionary<string, string?> BuildOpportunityRecordFields(
        CrmOpportunity opportunity
    )
    {
        var fields = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["estimatedAmount"] = opportunity.EstimatedAmount.ToString(
                System.Globalization.CultureInfo.InvariantCulture
            ),
            ["primaryContactRole"] = opportunity.PrimaryContactRole,
            ["solutionFitConfirmed"] = opportunity.SolutionFitConfirmed ? "true" : "false",
            ["partyId"] = opportunity.PartyId?.ToString(),
            ["accountId"] = opportunity.AccountId?.ToString(),
            ["targetCloseDate"] = opportunity.TargetCloseDate?.ToString("O"),
            ["closeNotes"] = opportunity.CloseNotes,
            ["lossReasonCode"] = opportunity.LossReasonCode,
            ["competitorName"] = opportunity.CompetitorName,
        };

        if (!string.IsNullOrWhiteSpace(opportunity.ExitChecklistJson))
        {
            try
            {
                using var doc = JsonDocument.Parse(opportunity.ExitChecklistJson);
                if (doc.RootElement.ValueKind == JsonValueKind.Object)
                {
                    foreach (var prop in doc.RootElement.EnumerateObject())
                    {
                        if (ReservedWorkflowEvaluationKeys.Contains(prop.Name))
                        {
                            continue;
                        }

                        if (
                            prop.Value.ValueKind == JsonValueKind.Object
                            && string.Equals(
                                prop.Name,
                                "customFields",
                                StringComparison.OrdinalIgnoreCase
                            )
                        )
                        {
                            foreach (var cf in prop.Value.EnumerateObject())
                            {
                                if (ReservedWorkflowEvaluationKeys.Contains(cf.Name))
                                {
                                    continue;
                                }

                                var val = cf.Value.ToString();
                                fields[cf.Name] = val;
                                fields[$"custom:{cf.Name}"] = val;
                            }
                        }
                        else
                        {
                            var val = prop.Value.ToString();
                            fields[prop.Name] = val;
                            if (
                                !prop.Name.StartsWith("custom:", StringComparison.OrdinalIgnoreCase)
                            )
                            {
                                fields[$"custom:{prop.Name}"] = val;
                            }
                        }
                    }
                }
            }
            catch (JsonException)
            {
                // Ignore malformed JSON
            }
        }

        return fields;
    }
}
