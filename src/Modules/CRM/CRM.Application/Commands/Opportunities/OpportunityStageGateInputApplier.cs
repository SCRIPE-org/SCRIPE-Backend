using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Common;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Validates and snapshots transition gate fields and exit checklist metadata for <see cref="MoveOpportunityStageCommandHandler"/>.
/// </summary>
internal static class OpportunityStageGateInputApplier
{
    public static async Task<Error?> ApplyAndSnapshotStageGateFieldsAsync(
        CrmOpportunity opportunity,
        MoveOpportunityStageCommand request,
        Guid tenantId,
        IIdEncryptionService idEncryption,
        ICrmAccountPartyRefRepository? accountPartyRefRepository,
        ICrmContactPartyRefRepository? contactPartyRefRepository,
        ICrmPartyReadService? partyReadService,
        ICrmTenantUserLookupReader? tenantUserLookupReader,
        HashSet<string> reservedWorkflowKeys,
        CancellationToken ct
    )
    {
        if (!string.IsNullOrWhiteSpace(request.AccountId))
        {
            var err = await ApplyAccountRefAsync(opportunity, request.AccountId, tenantId, idEncryption, accountPartyRefRepository, ct);
            if (err != null) return err;
        }

        Guid? resolvedContactIdToSnapshot = null;
        if (!string.IsNullOrWhiteSpace(request.ContactId))
        {
            var contactResult = await ResolveAndApplyContactRefAsync(
                opportunity, request.ContactId, tenantId, idEncryption, contactPartyRefRepository, partyReadService, ct
            );
            if (contactResult.IsFailure) return contactResult.Error;
            resolvedContactIdToSnapshot = contactResult.Value;
        }

        if (!string.IsNullOrWhiteSpace(request.PartyId))
        {
            var partyErr = await ApplyPartyRefAsync(
                opportunity, request.PartyId, tenantId, idEncryption, partyReadService, accountPartyRefRepository, contactPartyRefRepository, ct
            );
            if (partyErr != null) return partyErr;
        }

        if (!string.IsNullOrWhiteSpace(request.OwnerUserId))
        {
            var ownerErr = await ApplyOwnerRefAsync(
                opportunity, request.OwnerUserId, tenantId, idEncryption, tenantUserLookupReader, ct
            );
            if (ownerErr != null) return ownerErr;
        }

        var scalarErr = ApplyScalarOpportunityFields(opportunity, request);
        if (scalarErr != null) return scalarErr;

        UpdateExitChecklistJson(opportunity, request, resolvedContactIdToSnapshot, reservedWorkflowKeys);
        return null;
    }

    private static async Task<Error?> ApplyAccountRefAsync(
        CrmOpportunity opportunity,
        string rawAccountId,
        Guid tenantId,
        IIdEncryptionService idEncryption,
        ICrmAccountPartyRefRepository? accountPartyRefRepository,
        CancellationToken ct
    )
    {
        var decryptedAcc = CrmReferenceValidationHelper.DecryptRequiredId(
            idEncryption, rawAccountId, "CRM_INVALID_ACCOUNT_ID", "The specified account ID is invalid."
        );
        if (decryptedAcc.IsFailure) return decryptedAcc.Error;

        if (accountPartyRefRepository != null)
        {
            var verifiedAccount = await CrmReferenceValidationHelper.ResolveTenantAccountAsync(
                tenantId, decryptedAcc.Value, accountPartyRefRepository, ct
            );
            if (verifiedAccount.IsFailure) return verifiedAccount.Error;

            opportunity.AccountId = verifiedAccount.Value.AccountId;
            if (!opportunity.PartyId.HasValue && verifiedAccount.Value.PartyId != Guid.Empty)
                opportunity.PartyId = verifiedAccount.Value.PartyId;
        }
        else
        {
            opportunity.AccountId = decryptedAcc.Value;
        }

        return null;
    }

    private static async Task<Result<Guid>> ResolveAndApplyContactRefAsync(
        CrmOpportunity opportunity,
        string rawContactId,
        Guid tenantId,
        IIdEncryptionService idEncryption,
        ICrmContactPartyRefRepository? contactPartyRefRepository,
        ICrmPartyReadService? partyReadService,
        CancellationToken ct
    )
    {
        var decryptedContact = CrmReferenceValidationHelper.DecryptRequiredId(
            idEncryption, rawContactId, "CRM_INVALID_CONTACT_ID", "The specified contact ID is invalid."
        );
        if (decryptedContact.IsFailure) return decryptedContact.Error;

        if (contactPartyRefRepository != null || partyReadService != null)
        {
            var verifiedContact = await CrmReferenceValidationHelper.ResolveTenantContactOrPartyAsync(
                tenantId, decryptedContact.Value, contactPartyRefRepository, partyReadService, ct
            );
            if (verifiedContact.IsFailure) return verifiedContact.Error;

            if (!opportunity.PartyId.HasValue)
                opportunity.PartyId = verifiedContact.Value.PersonPartyId;
            if (!opportunity.AccountId.HasValue && verifiedContact.Value.PrimaryAccountId.HasValue)
                opportunity.AccountId = verifiedContact.Value.PrimaryAccountId.Value;

            return verifiedContact.Value.PersonPartyId;
        }

        if (!opportunity.PartyId.HasValue)
            opportunity.PartyId = decryptedContact.Value;
        return decryptedContact.Value;
    }

    private static async Task<Error?> ApplyPartyRefAsync(
        CrmOpportunity opportunity,
        string rawPartyId,
        Guid tenantId,
        IIdEncryptionService idEncryption,
        ICrmPartyReadService? partyReadService,
        ICrmAccountPartyRefRepository? accountPartyRefRepository,
        ICrmContactPartyRefRepository? contactPartyRefRepository,
        CancellationToken ct
    )
    {
        var decryptedParty = CrmReferenceValidationHelper.DecryptRequiredId(
            idEncryption, rawPartyId, "CRM_INVALID_PARTY_ID", "The specified party ID is invalid."
        );
        if (decryptedParty.IsFailure) return decryptedParty.Error;

        if (partyReadService != null || accountPartyRefRepository != null || contactPartyRefRepository != null)
        {
            var verifiedParty = await CrmReferenceValidationHelper.ResolveTenantPartyAsync(
                tenantId, decryptedParty.Value, partyReadService, accountPartyRefRepository, contactPartyRefRepository, ct
            );
            if (verifiedParty.IsFailure) return verifiedParty.Error;
            opportunity.PartyId = verifiedParty.Value;
        }
        else
        {
            opportunity.PartyId = decryptedParty.Value;
        }

        return null;
    }

    private static async Task<Error?> ApplyOwnerRefAsync(
        CrmOpportunity opportunity,
        string rawOwnerUserId,
        Guid tenantId,
        IIdEncryptionService idEncryption,
        ICrmTenantUserLookupReader? tenantUserLookupReader,
        CancellationToken ct
    )
    {
        var decryptedOwner = CrmReferenceValidationHelper.DecryptRequiredId(
            idEncryption, rawOwnerUserId, "CRM_INVALID_USER_ID", "The specified owner user ID is invalid."
        );
        if (decryptedOwner.IsFailure) return decryptedOwner.Error;

        var ownerError = await CrmReferenceValidationHelper.ValidateActiveUserAsync(
            tenantUserLookupReader,
            tenantId,
            decryptedOwner.Value,
            "CRM_INVALID_USER_ID",
            "The specified owner user does not belong to the active workspace or is inactive.",
            ct
        );
        if (ownerError != null) return ownerError;

        opportunity.OwnerUserId = decryptedOwner.Value;
        return null;
    }

    private static Error? ApplyScalarOpportunityFields(CrmOpportunity opportunity, MoveOpportunityStageCommand request)
    {
        if (request.DiscountPercent.HasValue && (request.DiscountPercent.Value < 0m || request.DiscountPercent.Value > 100m))
            return Error.Validation("CRM_INVALID_DISCOUNT_PERCENT", "Discount percent must be between 0 and 100.");

        if (request.NextStepSummary != null && request.NextStepSummary.Trim().Length > 500)
            return Error.Validation("CRM_VALIDATION_FAILED", "Next step summary cannot exceed 500 characters.");

        if (request.ActualAmount.HasValue && request.ActualAmount.Value > 0)
            opportunity.EstimatedAmount = request.ActualAmount.Value;
        else if (request.EstimatedAmount.HasValue)
        {
            if (request.EstimatedAmount.Value < 0m)
                return Error.Validation("CRM_VALIDATION_FAILED", "Estimated amount cannot be negative.");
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
                var existingDict = JsonSerializer.Deserialize<Dictionary<string, object?>>(opportunity.ExitChecklistJson);
                if (existingDict != null)
                {
                    foreach (var kv in existingDict) checklistDict[kv.Key] = kv.Value;
                }
            }
            catch (JsonException) { /* Ignore legacy JSON format */ }
        }

        if (!string.IsNullOrWhiteSpace(opportunity.PrimaryContactRole))
            checklistDict["primaryContactRole"] = opportunity.PrimaryContactRole;
        if (opportunity.SolutionFitConfirmed)
            checklistDict["solutionFitConfirmed"] = true;
        else if (request.SolutionFitConfirmed == false)
            checklistDict.Remove("solutionFitConfirmed");
        if (opportunity.PartyId.HasValue)
            checklistDict["partyLinked"] = true;
        if (resolvedContactIdToSnapshot.HasValue)
            checklistDict["contactId"] = resolvedContactIdToSnapshot.Value.ToString();
        if (request.DiscountPercent.HasValue)
            checklistDict["discountPercent"] = request.DiscountPercent.Value;

        if (request.NextStepSummary != null)
        {
            var trimmedNextStep = request.NextStepSummary.Trim();
            if (trimmedNextStep.Length > 0) checklistDict["nextStepSummary"] = trimmedNextStep;
            else checklistDict.Remove("nextStepSummary");
        }

        if (request.CustomFields is { Count: > 0 })
        {
            var customMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (checklistDict.TryGetValue("customFields", out var existingCustomObj)
                && existingCustomObj is JsonElement existingCustomEl
                && existingCustomEl.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in existingCustomEl.EnumerateObject())
                    customMap[prop.Name] = prop.Value.ToString();
            }

            foreach (var kv in request.CustomFields)
            {
                if (string.IsNullOrWhiteSpace(kv.Key)) continue;
                var trimmedKey = kv.Key.Trim();
                var rawCustomKey = trimmedKey.StartsWith("custom:", StringComparison.OrdinalIgnoreCase)
                    ? trimmedKey["custom:".Length..].Trim()
                    : trimmedKey;

                if (string.IsNullOrWhiteSpace(rawCustomKey)
                    || reservedWorkflowKeys.Contains(rawCustomKey)
                    || PermittedExitFieldKeys.All.Contains(rawCustomKey))
                    continue;

                customMap[rawCustomKey] = kv.Value ?? string.Empty;
            }

            if (customMap.Count > 0) checklistDict["customFields"] = customMap;
        }

        if (checklistDict.Count > 0)
            opportunity.ExitChecklistJson = JsonSerializer.Serialize(checklistDict);
    }
}
