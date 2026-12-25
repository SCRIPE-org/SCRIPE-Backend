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
internal static partial class OpportunityStageGateInputApplier
{
    public static async Task<Error?> ApplyAndSnapshotStageGateFieldsAsync(
        CrmOpportunity opportunity,
        MoveOpportunityStageCommand request,
        Guid tenantId,
        IIdEncryptionService idEncryption,
        ICrmAccountPartyRefRepository? accountPartyRefRepository,
        ICrmContactPartyRefRepository? contactPartyRefRepository,
        ICrmContactDirectoryReadService? partyReadService,
        ICrmTenantUserLookupReader? tenantUserLookupReader,
        HashSet<string> reservedWorkflowKeys,
        CancellationToken ct
    )
    {
        if (!string.IsNullOrWhiteSpace(request.AccountId))
        {
            var err = await ApplyAccountRefAsync(
                opportunity,
                request.AccountId,
                tenantId,
                idEncryption,
                accountPartyRefRepository,
                ct
            );
            if (err != null)
                return err;
        }

        Guid? resolvedContactIdToSnapshot = null;
        if (!string.IsNullOrWhiteSpace(request.ContactId))
        {
            var contactResult = await ResolveAndApplyContactRefAsync(
                opportunity,
                request.ContactId,
                tenantId,
                idEncryption,
                contactPartyRefRepository,
                partyReadService,
                ct
            );
            if (contactResult.IsFailure)
                return contactResult.Error;
            resolvedContactIdToSnapshot = contactResult.Value;
        }

        if (!string.IsNullOrWhiteSpace(request.PartyId))
        {
            var partyErr = await ApplyPartyRefAsync(
                opportunity,
                request.PartyId,
                tenantId,
                idEncryption,
                partyReadService,
                accountPartyRefRepository,
                contactPartyRefRepository,
                ct
            );
            if (partyErr != null)
                return partyErr;
        }

        if (!string.IsNullOrWhiteSpace(request.OwnerUserId))
        {
            var ownerErr = await ApplyOwnerRefAsync(
                opportunity,
                request.OwnerUserId,
                tenantId,
                idEncryption,
                tenantUserLookupReader,
                ct
            );
            if (ownerErr != null)
                return ownerErr;
        }

        var scalarErr = ApplyScalarOpportunityFields(opportunity, request);
        if (scalarErr != null)
            return scalarErr;

        UpdateExitChecklistJson(
            opportunity,
            request,
            resolvedContactIdToSnapshot,
            reservedWorkflowKeys
        );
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
            idEncryption,
            rawAccountId,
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
        ICrmContactDirectoryReadService? partyReadService,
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
            partyReadService != null
            || accountPartyRefRepository != null
            || contactPartyRefRepository != null
        )
        {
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
            idEncryption,
            rawOwnerUserId,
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

        opportunity.OwnerUserId = decryptedOwner.Value;
        return null;
    }
}
