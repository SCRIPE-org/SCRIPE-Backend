using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Common;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Validates and applies dynamic transition fields and contact references for <see cref="MoveLeadStageCommandHandler"/>.
/// </summary>
internal static class LeadStageDynamicInputApplier
{
    public static async Task<Error?> ApplyDynamicInputsAndVerifyContactsAsync(
        CrmLead lead,
        MoveLeadStageCommand request,
        Guid tenantId,
        IIdEncryptionService idEncryption,
        ICrmAccountContactRefRepository? accountContactRefRepository,
        ICrmPersonContactRefRepository? personContactRefRepository,
        ICrmContactDirectoryReadService? contactReadService,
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

            if (accountContactRefRepository != null)
            {
                var verifiedAccount = await CrmReferenceValidationHelper.ResolveTenantAccountAsync(
                    tenantId,
                    decryptedAcc.Value,
                    accountContactRefRepository,
                    ct
                );
                if (verifiedAccount.IsFailure)
                    return verifiedAccount.Error;

                lead.AccountId = verifiedAccount.Value.AccountId;
                if (
                    !lead.OrganizationContactId.HasValue
                    && verifiedAccount.Value.CanonicalContactId != Guid.Empty
                )
                    lead.OrganizationContactId = verifiedAccount.Value.CanonicalContactId;
                if (!lead.VerifiedContactId.HasValue && verifiedAccount.Value.CanonicalContactId != Guid.Empty)
                    lead.VerifiedContactId = verifiedAccount.Value.CanonicalContactId;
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

            if (personContactRefRepository != null || contactReadService != null)
            {
                var verifiedContact =
                    await CrmReferenceValidationHelper.ResolveTenantContactOrContactAsync(
                        tenantId,
                        decryptedContact.Value,
                        personContactRefRepository,
                        contactReadService,
                        ct
                    );
                if (verifiedContact.IsFailure)
                    return verifiedContact.Error;

                lead.PersonContactId ??= verifiedContact.Value.PersonContactId;
                lead.VerifiedContactId ??= verifiedContact.Value.PersonContactId;
                if (verifiedContact.Value.ContactRefId.HasValue)
                    lead.ConvertedContactId ??= verifiedContact.Value.ContactRefId.Value;
                if (!lead.AccountId.HasValue && verifiedContact.Value.PrimaryAccountId.HasValue)
                    lead.AccountId = verifiedContact.Value.PrimaryAccountId.Value;
            }
            else
            {
                lead.PersonContactId ??= decryptedContact.Value;
                lead.VerifiedContactId ??= decryptedContact.Value;
            }
        }

        if (!string.IsNullOrWhiteSpace(request.CanonicalContactId))
        {
            var err = await ApplyContactReferenceAsync(
                lead,
                request.CanonicalContactId,
                tenantId,
                idEncryption,
                contactReadService,
                accountContactRefRepository,
                personContactRefRepository,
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

    private static async Task<Error?> ApplyContactReferenceAsync(
        CrmLead lead,
        string rawContactId,
        Guid tenantId,
        IIdEncryptionService idEncryption,
        ICrmContactDirectoryReadService? contactReadService,
        ICrmAccountContactRefRepository? accountContactRefRepository,
        ICrmPersonContactRefRepository? personContactRefRepository,
        CancellationToken ct
    )
    {
        var decryptedContact = CrmReferenceValidationHelper.DecryptRequiredId(
            idEncryption,
            rawContactId,
            "CRM_INVALID_CONTACT_ID",
            "The specified contact ID is invalid."
        );
        if (decryptedContact.IsFailure)
            return decryptedContact.Error;

        if (
            contactReadService == null
            && accountContactRefRepository == null
            && personContactRefRepository == null
        )
        {
            lead.VerifiedContactId = decryptedContact.Value;
            return null;
        }

        var verifiedContact = await CrmReferenceValidationHelper.ResolveTenantContactAsync(
            tenantId,
            decryptedContact.Value,
            contactReadService,
            accountContactRefRepository,
            personContactRefRepository,
            ct
        );
        if (verifiedContact.IsFailure)
            return verifiedContact.Error;

        lead.VerifiedContactId = verifiedContact.Value;
        if (contactReadService != null)
        {
            var contactSummary = await contactReadService.GetContactSummaryAsync(verifiedContact.Value, ct);
            if (
                contactSummary != null
                && string.Equals(
                    contactSummary.ContactKind,
                    "Organization",
                    StringComparison.OrdinalIgnoreCase
                )
            )
                lead.OrganizationContactId ??= contactSummary.ContactId;
            else
                lead.PersonContactId ??= verifiedContact.Value;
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
