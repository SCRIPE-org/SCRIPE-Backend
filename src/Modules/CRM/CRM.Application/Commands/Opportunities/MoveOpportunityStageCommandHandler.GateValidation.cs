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
    private async Task<Error?> EvaluateStageExitGatesWithTenantSettingsAsync(
        Guid tenantId,
        CrmOpportunity opportunity,
        List<CrmPipelineStage> stages,
        CrmPipelineStage? currentStage,
        CrmPipelineStage targetStage,
        bool hasConfiguredTransitions,
        CancellationToken ct
    )
    {
        var dealContactRoles = await _opportunityRepository.GetContactRolesAsync(
            opportunity.Id,
            ct
        );
        var tenantSettings =
            _settingsRepository != null
                ? await _settingsRepository.GetOrCreateTenantSettingsAsync(tenantId, ct)
                : null;
        var isAdvisory = string.Equals(
            tenantSettings?.StageGateStrictness,
            "advisory",
            StringComparison.OrdinalIgnoreCase
        );
        var canBypass =
            isAdvisory
            && (
                _currentUser.IsSystemProtectedAdmin
                || _currentUser.HasPermission("crm.opportunities.stage.override")
            );
        return ValidateStageExitGates(
            opportunity,
            stages,
            currentStage,
            targetStage,
            hasConfiguredTransitions,
            hasDealContactRole: dealContactRoles.Count > 0,
            requireVerifiedPartyOnProposal: tenantSettings?.RequireVerifiedPartyOnProposal ?? true,
            allowAdvisoryGateBypass: canBypass
        );
    }

    private static string? ResolveUserProvidedReason(MoveOpportunityStageCommand request) =>
        !string.IsNullOrWhiteSpace(request.Reason) ? request.Reason.Trim()
        : !string.IsNullOrWhiteSpace(request.StageTransitionNote)
            ? request.StageTransitionNote.Trim()
        : !string.IsNullOrWhiteSpace(request.CloseNotes) ? request.CloseNotes.Trim()
        : !string.IsNullOrWhiteSpace(request.LossReasonCode) ? request.LossReasonCode.Trim()
        : null;

    private static Error? ValidateStageExitGates(
        CrmOpportunity opportunity,
        List<CrmPipelineStage> stages,
        CrmPipelineStage? currentStage,
        CrmPipelineStage targetStage,
        bool hasConfiguredTransitions = false,
        bool hasDealContactRole = false,
        bool requireVerifiedPartyOnProposal = true,
        bool allowAdvisoryGateBypass = false
    )
    {
        var isTargetLost = string.Equals(
            targetStage.StatusCategory,
            "lost",
            StringComparison.OrdinalIgnoreCase
        );
        if (isTargetLost)
        {
            // Moving to lost / disqualified stage does not require verified party or forward traversed stage exit gates
            return null;
        }

        var isTargetDone = string.Equals(
            targetStage.StatusCategory,
            "done",
            StringComparison.OrdinalIgnoreCase
        );

        var requiresVerifiedParty = hasConfiguredTransitions
            ? targetStage.RequiresVerifiedParty()
            : targetStage.RequiresVerifiedParty(
                stages
                    .OrderBy(s => s.SortOrder)
                    .FirstOrDefault(s => s.RequiresVerifiedParty())
                    ?.SortOrder
            );

        if (
            requiresVerifiedParty
            && (isTargetDone || requireVerifiedPartyOnProposal)
            && !opportunity.PartyId.HasValue
        )
        {
            return Error.Validation(
                "CRM_OPPORTUNITY_PARTY_REQUIRED",
                "A verified Customer Account or Contact must be linked before advancing to Proposal, closing Won, or requesting fulfillment."
            );
        }

        if (allowAdvisoryGateBypass && !isTargetDone)
        {
            return null;
        }

        var isForwardToDone =
            hasConfiguredTransitions
            && currentStage != null
            && string.Equals(targetStage.StatusCategory, "done", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(
                currentStage.StatusCategory,
                "done",
                StringComparison.OrdinalIgnoreCase
            );

        if (
            currentStage != null
            && (targetStage.SortOrder > currentStage.SortOrder || isForwardToDone)
        )
        {
            var traversedStages = hasConfiguredTransitions
                ? (
                    !string.IsNullOrWhiteSpace(currentStage.RequiredExitFieldsJson)
                        ? new[] { currentStage }
                        : Array.Empty<CrmPipelineStage>()
                )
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
                                )
                                && (
                                    !opportunity.OwnerUserId.HasValue
                                    || opportunity.OwnerUserId.Value == Guid.Empty
                                )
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
}
