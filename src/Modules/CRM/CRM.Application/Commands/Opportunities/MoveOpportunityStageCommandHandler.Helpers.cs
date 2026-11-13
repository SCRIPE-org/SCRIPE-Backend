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
        else if (request.SolutionFitConfirmed == false)
        {
            checklistDict.Remove("solutionFitConfirmed");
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
}
