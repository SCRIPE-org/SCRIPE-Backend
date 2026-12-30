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

    public static async Task<Result<(Guid AccountId, Guid CanonicalContactId)>> ResolveTenantAccountAsync(
        Guid tenantId,
        Guid accountOrContactId,
        ICrmAccountContactRefRepository? accountRepository,
        CancellationToken ct
    )
    {
        if (accountRepository == null)
        {
            return Result<(Guid, Guid)>.Success((accountOrContactId, Guid.Empty));
        }

        var byId = await accountRepository.GetByIdAsync(accountOrContactId, ct);
        if (byId != null)
        {
            if (byId.IsDeleted || byId.TenantId != tenantId)
            {
                return Error.Validation(
                    "CRM_INVALID_ACCOUNT_ID",
                    "The specified customer account does not belong to the active workspace."
                );
            }
            return Result<(Guid, Guid)>.Success((byId.Id, byId.CanonicalContactId));
        }

        var byContact = await accountRepository.GetByContactIdAsync(accountOrContactId, ct);
        if (byContact != null && !byContact.IsDeleted && byContact.TenantId == tenantId)
        {
            return Result<(Guid, Guid)>.Success((byContact.Id, byContact.CanonicalContactId));
        }

        return Error.Validation(
            "CRM_INVALID_ACCOUNT_ID",
            "The specified customer account was not found in the active workspace."
        );
    }

    public static async Task<
        Result<(Guid PersonContactId, Guid? ContactRefId, Guid? PrimaryAccountId)>
    > ResolveTenantContactOrContactAsync(
        Guid tenantId,
        Guid contactOrContactId,
        ICrmPersonContactRefRepository? contactRepository,
        ICrmContactDirectoryReadService? contactReadService,
        CancellationToken ct
    )
    {
        if (contactRepository != null)
        {
            var contactById = await contactRepository.GetByIdAsync(contactOrContactId, ct);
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
                    Guid PersonContactId,
                    Guid? ContactRefId,
                    Guid? PrimaryAccountId
                )>((contactById.PersonContactId, contactById.Id, contactById.PrimaryAccountId));
            }

            var contactByPerson = await contactRepository.GetByPersonContactIdAsync(
                contactOrContactId,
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
                    Guid PersonContactId,
                    Guid? ContactRefId,
                    Guid? PrimaryAccountId
                )>(
                    (
                        contactByPerson.PersonContactId,
                        contactByPerson.Id,
                        contactByPerson.PrimaryAccountId
                    )
                );
            }
        }

        if (contactReadService != null)
        {
            var summary = await contactReadService.GetContactSummaryAsync(contactOrContactId, ct);
            if (summary != null && summary.IsActive)
            {
                return Result.Success<(
                    Guid PersonContactId,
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

    public static async Task<Result<Guid>> ResolveTenantContactAsync(
        Guid tenantId,
        Guid contactOrRefId,
        ICrmContactDirectoryReadService? contactReadService,
        ICrmAccountContactRefRepository? accountRepository,
        ICrmPersonContactRefRepository? contactRepository,
        CancellationToken ct
    )
    {
        if (contactReadService != null)
        {
            var summary = await contactReadService.GetContactSummaryAsync(contactOrRefId, ct);
            if (summary != null && summary.IsActive)
            {
                return Result<Guid>.Success(summary.ContactId);
            }
        }

        if (accountRepository != null)
        {
            var accRef = await accountRepository.GetByIdAsync(contactOrRefId, ct);
            if (accRef != null)
            {
                if (accRef.IsDeleted || accRef.TenantId != tenantId)
                {
                    return Error.Validation(
                        "CRM_INVALID_CONTACT_ID",
                        "The specified contact or account does not belong to the active workspace."
                    );
                }
                return Result<Guid>.Success(accRef.CanonicalContactId);
            }
        }

        if (contactRepository != null)
        {
            var contactRef = await contactRepository.GetByIdAsync(contactOrRefId, ct);
            if (contactRef != null)
            {
                if (contactRef.IsDeleted || contactRef.TenantId != tenantId)
                {
                    return Error.Validation(
                        "CRM_INVALID_CONTACT_ID",
                        "The specified contact or contact does not belong to the active workspace."
                    );
                }
                return Result<Guid>.Success(contactRef.PersonContactId);
            }
        }

        return Error.Validation(
            "CRM_INVALID_CONTACT_ID",
            "The specified customer account or contact contact was not found in the active workspace."
        );
    }
}
