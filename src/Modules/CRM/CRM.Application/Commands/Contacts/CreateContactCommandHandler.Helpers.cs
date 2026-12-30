using Core.Application.Common;
using CRM.Application.DTOs.Contacts;
using CRM.Domain.Entities;

namespace CRM.Application.Commands.Contacts;

/// <summary>
/// Resolution and provisioning helpers for <see cref="CreateContactCommandHandler"/>.
/// </summary>
public sealed partial class CreateContactCommandHandler
{
    private async Task<Result<Guid>> ResolvePersonContactIdAsync(
        CreateContactCommand request,
        CancellationToken ct
    )
    {
        Guid? decryptedPersonId = null;
        if (!string.IsNullOrWhiteSpace(request.PersonContactId))
        {
            decryptedPersonId = _idEncryption.TryDecrypt(request.PersonContactId);
        }
        else if (!string.IsNullOrWhiteSpace(request.FullNameEn) && _contactWriteFacade != null)
        {
            var ensuredPersonId = await _contactWriteFacade.EnsurePersonContactAsync(
                request.FullNameEn.Trim(),
                request.FullNameAr?.Trim(),
                ct
            );

            if (!string.IsNullOrWhiteSpace(request.Email))
            {
                await _contactWriteFacade.EnsureContactPointAsync(
                    ensuredPersonId,
                    "Email",
                    request.Email.Trim(),
                    true,
                    ct
                );
            }

            if (!string.IsNullOrWhiteSpace(request.Phone))
            {
                await _contactWriteFacade.EnsureContactPointAsync(
                    ensuredPersonId,
                    "Phone",
                    request.Phone.Trim(),
                    true,
                    ct
                );
            }

            decryptedPersonId = ensuredPersonId;
        }

        if (!decryptedPersonId.HasValue || decryptedPersonId.Value == Guid.Empty)
        {
            return Error.Validation(
                "CRM_CONTACT_INVALID_CONTACT",
                "A valid contact selection or contact full name is required."
            );
        }

        return decryptedPersonId.Value;
    }

    private async Task<
        Result<(Guid? PrimaryAccountId, CrmAccountContactRef? LinkedAccountRef)>
    > ResolvePrimaryAccountAsync(
        CreateContactCommand request,
        Guid tenantId,
        Guid personContactId,
        CancellationToken ct
    )
    {
        Guid? primaryAccountId = null;
        CrmAccountContactRef? linkedAccountRef = null;
        if (!string.IsNullOrWhiteSpace(request.PrimaryAccountId))
        {
            var decAcc = _idEncryption.TryDecrypt(request.PrimaryAccountId);
            if (!decAcc.HasValue || decAcc.Value == Guid.Empty)
            {
                return Error.Validation(
                    "CRM_CONTACT_INVALID_ACCOUNT",
                    "Invalid primary account identifier."
                );
            }

            var acc = await _accountRepository.GetByIdAsync(decAcc.Value, ct);
            if (acc == null || acc.TenantId != tenantId || acc.IsDeleted)
            {
                return Error.NotFound(
                    "CRM_ACCOUNT_NOT_FOUND",
                    "The specified primary account does not exist."
                );
            }
            primaryAccountId = decAcc.Value;
            linkedAccountRef = acc;
        }

        if (linkedAccountRef != null && _contactWriteFacade != null)
        {
            await _contactWriteFacade.EnsureRelationshipAsync(
                linkedAccountRef.CanonicalContactId,
                personContactId,
                "PrimaryContact",
                ct
            );
        }

        return (primaryAccountId, linkedAccountRef);
    }

    private async Task<Result<(Guid OwnerUserId, Guid? OwnerTeamId)>> ResolveOwnerContextAsync(
        CreateContactCommand request,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct
    )
    {
        var ownerUserId = callerUserId;
        if (!string.IsNullOrWhiteSpace(request.OwnerUserId))
        {
            var decOwner = _idEncryption.TryDecrypt(request.OwnerUserId);
            if (!decOwner.HasValue || decOwner.Value == Guid.Empty)
            {
                return Error.Validation(
                    "CRM_CONTACT_INVALID_OWNER",
                    "Invalid owner user identifier."
                );
            }

            if (_referenceGuard != null)
            {
                var ownerErr = await _referenceGuard.VerifyActiveUserAsync(
                    tenantId,
                    decOwner.Value,
                    ct
                );
                if (ownerErr != null)
                {
                    return ownerErr;
                }
            }
            ownerUserId = decOwner.Value;
        }

        Guid? ownerTeamId = null;
        if (!string.IsNullOrWhiteSpace(request.OwnerTeamId))
        {
            var decTeam = _idEncryption.TryDecrypt(request.OwnerTeamId);
            if (!decTeam.HasValue || decTeam.Value == Guid.Empty)
            {
                return Error.Validation(
                    "CRM_CONTACT_INVALID_TEAM",
                    "Invalid owner team identifier."
                );
            }

            if (_referenceGuard != null)
            {
                var teamErr = await _referenceGuard.VerifyActiveTeamAsync(
                    tenantId,
                    decTeam.Value,
                    ct
                );
                if (teamErr != null)
                {
                    return teamErr;
                }
            }
            ownerTeamId = decTeam.Value;
        }

        return (ownerUserId, ownerTeamId);
    }
}
