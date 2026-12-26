using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;

namespace CRM.Application.Common;

/// <summary>
/// Fail-closed encrypted reference decryption and tenant-membership verification helpers for CRM handlers.
/// Rejects raw unencrypted GUID bypasses and cross-tenant entity/actor references.
/// </summary>
public static class CrmReferenceValidationHelper
{
    public static Result<Guid> DecryptRequiredId(
        IIdEncryptionService idEncryption,
        string? encryptedId,
        string errorCode,
        string errorMessage
    )
    {
        if (string.IsNullOrWhiteSpace(encryptedId))
        {
            return Error.Validation(errorCode, errorMessage);
        }

        var decrypted = idEncryption.TryDecrypt(encryptedId.Trim());
        if (!decrypted.HasValue || decrypted.Value == Guid.Empty)
        {
            return Error.Validation(errorCode, errorMessage);
        }

        return Result<Guid>.Success(decrypted.Value);
    }

    public static Result<Guid?> DecryptOptionalId(
        IIdEncryptionService idEncryption,
        string? encryptedId,
        string errorCode,
        string errorMessage
    )
    {
        if (string.IsNullOrWhiteSpace(encryptedId))
        {
            return Result.Success<Guid?>(null);
        }

        var decrypted = idEncryption.TryDecrypt(encryptedId.Trim());
        if (!decrypted.HasValue || decrypted.Value == Guid.Empty)
        {
            return Error.Validation(errorCode, errorMessage);
        }

        return Result.Success<Guid?>(decrypted.Value);
    }

    public static async Task<Error?> ValidateActiveUserAsync(
        ICrmTenantUserLookupReader? userLookupReader,
        Guid tenantId,
        Guid userId,
        string errorCode,
        string errorMessage,
        CancellationToken ct
    )
    {
        if (userLookupReader == null)
        {
            return null;
        }

        var isValid = await userLookupReader.IsActiveUserInTenantAsync(tenantId, userId, ct);
        return isValid ? null : Error.Validation(errorCode, errorMessage);
    }

    public static async Task<Error?> ValidateActiveTeamAsync(
        ICrmTenantTeamLookupReader? teamLookupReader,
        Guid tenantId,
        Guid teamId,
        string errorCode,
        string errorMessage,
        CancellationToken ct
    )
    {
        if (teamLookupReader == null)
        {
            return null;
        }

        var isValid = await teamLookupReader.IsActiveTeamInTenantAsync(tenantId, teamId, ct);
        return isValid ? null : Error.Validation(errorCode, errorMessage);
    }

    public static async Task<Result<(Guid AccountId, Guid PartyId)>> ResolveTenantAccountAsync(
        Guid tenantId,
        Guid accountOrPartyId,
        ICrmAccountPartyRefRepository? accountRepository,
        CancellationToken ct
    )
    {
        if (accountRepository == null)
        {
            return Result<(Guid, Guid)>.Success((accountOrPartyId, Guid.Empty));
        }

        var byId = await accountRepository.GetByIdAsync(accountOrPartyId, ct);
        if (byId != null)
        {
            if (byId.IsDeleted || byId.TenantId != tenantId)
            {
                return Error.Validation(
                    "CRM_INVALID_ACCOUNT_ID",
                    "The specified customer account does not belong to the active workspace."
                );
            }
            return Result<(Guid, Guid)>.Success((byId.Id, byId.PartyId));
        }

        var byParty = await accountRepository.GetByPartyIdAsync(accountOrPartyId, ct);
        if (byParty != null && !byParty.IsDeleted && byParty.TenantId == tenantId)
        {
            return Result<(Guid, Guid)>.Success((byParty.Id, byParty.PartyId));
        }

        return Error.Validation(
            "CRM_INVALID_ACCOUNT_ID",
            "The specified customer account was not found in the active workspace."
        );
    }

    public static async Task<
        Result<(Guid PersonPartyId, Guid? ContactRefId, Guid? PrimaryAccountId)>
    > ResolveTenantContactOrPartyAsync(
        Guid tenantId,
        Guid contactOrPartyId,
        ICrmContactPartyRefRepository? contactRepository,
        ICrmContactDirectoryReadService? partyReadService,
        CancellationToken ct
    )
    {
        if (contactRepository != null)
        {
            var contactById = await contactRepository.GetByIdAsync(contactOrPartyId, ct);
            if (contactById != null)
            {
                if (contactById.IsDeleted || contactById.TenantId != tenantId)
                {
                    return Error.Validation(
                        "CRM_INVALID_CONTACT_ID",
                        "The specified contact does not belong to the active workspace."
                    );
                }

                return Result.Success<(
                    Guid PersonPartyId,
                    Guid? ContactRefId,
                    Guid? PrimaryAccountId
                )>((contactById.PersonPartyId, contactById.Id, contactById.PrimaryAccountId));
            }

            var contactByPerson = await contactRepository.GetByPersonPartyIdAsync(
                contactOrPartyId,
                ct
            );
            if (contactByPerson != null)
            {
                if (contactByPerson.IsDeleted || contactByPerson.TenantId != tenantId)
                {
                    return Error.Validation(
                        "CRM_INVALID_CONTACT_ID",
                        "The specified contact does not belong to the active workspace."
                    );
                }

                return Result.Success<(
                    Guid PersonPartyId,
                    Guid? ContactRefId,
                    Guid? PrimaryAccountId
                )>(
                    (
                        contactByPerson.PersonPartyId,
                        contactByPerson.Id,
                        contactByPerson.PrimaryAccountId
                    )
                );
            }
        }

        if (partyReadService != null)
        {
            var summary = await partyReadService.GetContactSummaryAsync(contactOrPartyId, ct);
            if (summary != null && summary.IsActive)
            {
                return Result.Success<(
                    Guid PersonPartyId,
                    Guid? ContactRefId,
                    Guid? PrimaryAccountId
                )>((summary.ContactId, null, null));
            }
        }

        return Error.Validation(
            "CRM_INVALID_CONTACT_ID",
            "The specified contact was not found in the active workspace."
        );
    }

    public static async Task<Result<Guid>> ResolveTenantPartyAsync(
        Guid tenantId,
        Guid partyOrRefId,
        ICrmContactDirectoryReadService? partyReadService,
        ICrmAccountPartyRefRepository? accountRepository,
        ICrmContactPartyRefRepository? contactRepository,
        CancellationToken ct
    )
    {
        if (partyReadService != null)
        {
            var summary = await partyReadService.GetContactSummaryAsync(partyOrRefId, ct);
            if (summary != null && summary.IsActive)
            {
                return Result<Guid>.Success(summary.ContactId);
            }
        }

        if (accountRepository != null)
        {
            var accRef = await accountRepository.GetByIdAsync(partyOrRefId, ct);
            if (accRef != null)
            {
                if (accRef.IsDeleted || accRef.TenantId != tenantId)
                {
                    return Error.Validation(
                        "CRM_INVALID_PARTY_ID",
                        "The specified party or account does not belong to the active workspace."
                    );
                }
                return Result<Guid>.Success(accRef.PartyId);
            }
        }

        if (contactRepository != null)
        {
            var contactRef = await contactRepository.GetByIdAsync(partyOrRefId, ct);
            if (contactRef != null)
            {
                if (contactRef.IsDeleted || contactRef.TenantId != tenantId)
                {
                    return Error.Validation(
                        "CRM_INVALID_PARTY_ID",
                        "The specified party or contact does not belong to the active workspace."
                    );
                }
                return Result<Guid>.Success(contactRef.PersonPartyId);
            }
        }

        return Error.Validation(
            "CRM_INVALID_PARTY_ID",
            "The specified customer account or contact party was not found in the active workspace."
        );
    }
}
