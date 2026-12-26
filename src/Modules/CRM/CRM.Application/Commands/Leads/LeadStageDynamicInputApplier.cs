using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Common;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Validates and applies dynamic transition fields and party references for <see cref="MoveLeadStageCommandHandler"/>.
/// </summary>
internal static class LeadStageDynamicInputApplier
{
    public static async Task<Error?> ApplyDynamicInputsAndVerifyPartiesAsync(
        CrmLead lead,
        MoveLeadStageCommand request,
        Guid tenantId,
        IIdEncryptionService idEncryption,
        ICrmAccountPartyRefRepository? accountPartyRefRepository,
        ICrmContactPartyRefRepository? contactPartyRefRepository,
        ICrmContactDirectoryReadService? partyReadService,
        ICrmTenantUserLookupReader? tenantUserLookupReader,
        CancellationToken ct
    )
    {
        if (!string.IsNullOrWhiteSpace(request.AccountId))
        {
            var decryptedAcc = CrmReferenceValidationHelper.DecryptRequiredId(
                idEncryption,
                request.AccountId,
                "CRM_INVALID_ACCOUNT_ID",
                "The specified account ID is invalid."
            );
            if (decryptedAcc.IsFailure)
                return decryptedAcc.Error;

            if (accountPartyRefRepository != null)
            {
                var verifiedAccount = await CrmReferenceValidationHelper.ResolveTenantAccountAsync(
                    tenantId,
                    decryptedAcc.Value,
                    accountPartyRefRepository,
                    ct
                );
                if (verifiedAccount.IsFailure)
                    return verifiedAccount.Error;

                lead.AccountId = verifiedAccount.Value.AccountId;
                if (
                    !lead.OrganizationPartyId.HasValue
                    && verifiedAccount.Value.PartyId != Guid.Empty
                )
                    lead.OrganizationPartyId = verifiedAccount.Value.PartyId;
                if (!lead.VerifiedPartyId.HasValue && verifiedAccount.Value.PartyId != Guid.Empty)
                    lead.VerifiedPartyId = verifiedAccount.Value.PartyId;
            }
            else
            {
                lead.AccountId = decryptedAcc.Value;
            }
        }

        if (!string.IsNullOrWhiteSpace(request.ContactId))
        {
            var decryptedContact = CrmReferenceValidationHelper.DecryptRequiredId(
                idEncryption,
                request.ContactId,
                "CRM_INVALID_CONTACT_ID",
                "The specified contact ID is invalid."
            );
            if (decryptedContact.IsFailure)
                return decryptedContact.Error;

            if (contactPartyRefRepository != null || partyReadService != null)
            {
                var verifiedContact =
                    await CrmReferenceValidationHelper.ResolveTenantContactOrPartyAsync(
                        tenantId,
                        decryptedContact.Value,
                        contactPartyRefRepository,
                        partyReadService,
                        ct
                    );
                if (verifiedContact.IsFailure)
                    return verifiedContact.Error;

                lead.PersonPartyId ??= verifiedContact.Value.PersonPartyId;
                lead.VerifiedPartyId ??= verifiedContact.Value.PersonPartyId;
                if (verifiedContact.Value.ContactRefId.HasValue)
                    lead.ConvertedContactId ??= verifiedContact.Value.ContactRefId.Value;
                if (!lead.AccountId.HasValue && verifiedContact.Value.PrimaryAccountId.HasValue)
                    lead.AccountId = verifiedContact.Value.PrimaryAccountId.Value;
            }
            else
            {
                lead.PersonPartyId ??= decryptedContact.Value;
                lead.VerifiedPartyId ??= decryptedContact.Value;
            }
        }

        if (!string.IsNullOrWhiteSpace(request.PartyId))
        {
            var err = await ApplyPartyReferenceAsync(
                lead,
                request.PartyId,
                tenantId,
                idEncryption,
                partyReadService,
                accountPartyRefRepository,
                contactPartyRefRepository,
                ct
            );
            if (err != null)
                return err;
        }

        if (!string.IsNullOrWhiteSpace(request.OwnerUserId))
        {
            var decryptedOwner = CrmReferenceValidationHelper.DecryptRequiredId(
                idEncryption,
                request.OwnerUserId,
                "CRM_INVALID_USER_ID",
                "The specified owner user ID is invalid."
            );
            if (decryptedOwner.IsFailure)
                return decryptedOwner.Error;

            var ownerError = await CrmReferenceValidationHelper.ValidateActiveUserAsync(
                tenantUserLookupReader,
                tenantId,
                decryptedOwner.Value,
                "CRM_INVALID_USER_ID",
                "The specified owner user does not belong to the active workspace or is inactive.",
                ct
            );
            if (ownerError != null)
                return ownerError;

            lead.AssignOwner(decryptedOwner.Value, lead.OwnerTeamId);
        }

        if (request.NextStepSummary != null && request.NextStepSummary.Trim().Length > 500)
        {
            return Error.Validation(
                "CRM_VALIDATION_FAILED",
                "Next step summary cannot exceed 500 characters."
            );
        }

        ApplyScalarLeadInputs(lead, request);
        return null;
    }

    private static async Task<Error?> ApplyPartyReferenceAsync(
        CrmLead lead,
        string rawPartyId,
        Guid tenantId,
        IIdEncryptionService idEncryption,
        ICrmContactDirectoryReadService? partyReadService,
        ICrmAccountPartyRefRepository? accountPartyRefRepository,
        ICrmContactPartyRefRepository? contactPartyRefRepository,
        CancellationToken ct
    )
    {
        var decryptedParty = CrmReferenceValidationHelper.DecryptRequiredId(
            idEncryption,
            rawPartyId,
            "CRM_INVALID_PARTY_ID",
            "The specified party ID is invalid."
        );
        if (decryptedParty.IsFailure)
            return decryptedParty.Error;

        if (
            partyReadService == null
            && accountPartyRefRepository == null
            && contactPartyRefRepository == null
        )
        {
            lead.VerifiedPartyId = decryptedParty.Value;
            return null;
        }

        var verifiedParty = await CrmReferenceValidationHelper.ResolveTenantPartyAsync(
            tenantId,
            decryptedParty.Value,
            partyReadService,
            accountPartyRefRepository,
            contactPartyRefRepository,
            ct
        );
        if (verifiedParty.IsFailure)
            return verifiedParty.Error;

        lead.VerifiedPartyId = verifiedParty.Value;
        if (partyReadService != null)
        {
            var partySummary = await partyReadService.GetContactSummaryAsync(verifiedParty.Value, ct);
            if (
                partySummary != null
                && string.Equals(
                    partySummary.ContactKind,
                    "Organization",
                    StringComparison.OrdinalIgnoreCase
                )
            )
                lead.OrganizationPartyId ??= partySummary.ContactId;
            else
                lead.PersonPartyId ??= verifiedParty.Value;
        }

        return null;
    }

    private static void ApplyScalarLeadInputs(CrmLead lead, MoveLeadStageCommand request)
    {
        if (request.EstimatedValue is >= 0)
            lead.EstimatedValue = request.EstimatedValue.Value;
        if (!string.IsNullOrWhiteSpace(request.Currency))
            lead.Currency = request.Currency.Trim();
        if (!string.IsNullOrWhiteSpace(request.Reason))
            lead.Notes = request.Reason.Trim();
        if (!string.IsNullOrWhiteSpace(request.QualificationNotes))
            lead.QualificationNotes = request.QualificationNotes.Trim();
        else if (
            !string.IsNullOrWhiteSpace(request.NextStepSummary)
            && string.IsNullOrWhiteSpace(lead.QualificationNotes)
        )
            lead.QualificationNotes = request.NextStepSummary.Trim();

        if (!string.IsNullOrWhiteSpace(request.DisqualificationReasonCode))
        {
            lead.DisqualificationReasonCode = request.DisqualificationReasonCode.Trim();
            lead.DisqualificationReason = request.Reason?.Trim()
                ?? request.DisqualificationReasonCode.Trim();
        }
    }
}
