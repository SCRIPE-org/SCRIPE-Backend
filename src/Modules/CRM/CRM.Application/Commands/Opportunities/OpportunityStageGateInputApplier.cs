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
        ICrmAccountContactRefRepository? accountContactRefRepository,
        ICrmPersonContactRefRepository? personContactRefRepository,
        ICrmContactDirectoryReadService? contactReadService,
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
                accountContactRefRepository,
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
                personContactRefRepository,
                contactReadService,
                ct
            );
            if (contactResult.IsFailure)
                return contactResult.Error;
            resolvedContactIdToSnapshot = contactResult.Value;
        }

        if (!string.IsNullOrWhiteSpace(request.CanonicalContactId))
        {
            var contactErr = await ApplyContactRefAsync(
                opportunity,
                request.CanonicalContactId,
                tenantId,
                idEncryption,
                contactReadService,
                accountContactRefRepository,
                personContactRefRepository,
                ct
            );
            if (contactErr != null)
                return contactErr;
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
        ICrmAccountContactRefRepository? accountContactRefRepository,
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

            opportunity.AccountId = verifiedAccount.Value.AccountId;
            if (!opportunity.CanonicalContactId.HasValue && verifiedAccount.Value.CanonicalContactId != Guid.Empty)
                opportunity.CanonicalContactId = verifiedAccount.Value.CanonicalContactId;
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
        ICrmPersonContactRefRepository? personContactRefRepository,
        ICrmContactDirectoryReadService? contactReadService,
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

            if (!opportunity.CanonicalContactId.HasValue)
                opportunity.CanonicalContactId = verifiedContact.Value.PersonContactId;
            if (!opportunity.AccountId.HasValue && verifiedContact.Value.PrimaryAccountId.HasValue)
                opportunity.AccountId = verifiedContact.Value.PrimaryAccountId.Value;

            return verifiedContact.Value.PersonContactId;
        }

        if (!opportunity.CanonicalContactId.HasValue)
            opportunity.CanonicalContactId = decryptedContact.Value;
        return decryptedContact.Value;
    }

    private static async Task<Error?> ApplyContactRefAsync(
        CrmOpportunity opportunity,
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
            contactReadService != null
            || accountContactRefRepository != null
            || personContactRefRepository != null
        )
        {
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
            opportunity.CanonicalContactId = verifiedContact.Value;
        }
        else
        {
            opportunity.CanonicalContactId = decryptedContact.Value;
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
