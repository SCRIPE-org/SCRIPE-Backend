using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Common;
using CRM.Application.DTOs.Accounts;
using CRM.Application.Mapping;
using CRM.Domain.Entities;

namespace CRM.Application.Commands.Accounts;

/// <summary>
/// Auxiliary execution and mapping helpers for <see cref="CreateAccountCommandHandler"/>.
/// </summary>
public sealed partial class CreateAccountCommandHandler
{
    private async Task<Guid?> EnsureContactIdAsync(CreateAccountCommand request, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(request.CanonicalContactId))
        {
            return _idEncryption.TryDecrypt(request.CanonicalContactId);
        }

        if (!string.IsNullOrWhiteSpace(request.OrganizationNameEn) && _contactWriteFacade != null)
        {
            var ensuredContactId = await _contactWriteFacade.EnsureOrganizationContactAsync(
                request.OrganizationNameEn.Trim(),
                request.OrganizationNameAr?.Trim(),
                ct
            );

            if (!string.IsNullOrWhiteSpace(request.Email))
            {
                await _contactWriteFacade.EnsureContactPointAsync(
                    ensuredContactId,
                    "Email",
                    request.Email.Trim(),
                    true,
                    ct
                );
            }

            if (!string.IsNullOrWhiteSpace(request.Phone))
            {
                await _contactWriteFacade.EnsureContactPointAsync(
                    ensuredContactId,
                    "Phone",
                    request.Phone.Trim(),
                    true,
                    ct
                );
            }

            return ensuredContactId;
        }

        return null;
    }

    private async Task<Result<CrmAccountDto>> BuildReplayResponseAsync(
        CrmIdempotencyReceipt receipt,
        CreateAccountCommand request,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct
    )
    {
        if (receipt.TargetEntityId.HasValue)
        {
            var existingAccount = await _accountRepository.GetByIdAsync(
                receipt.TargetEntityId.Value,
                ct
            );
            if (
                existingAccount is null
                || existingAccount.TenantId != tenantId
                || existingAccount.IsDeleted
            )
            {
                return Error.NotFound("CRM_ACCOUNT_NOT_FOUND", "Account not found.");
            }

            if (_visibilityPolicy is not null)
            {
                var canView = await _visibilityPolicy.CanViewRecordAsync(
                    existingAccount,
                    tenantId,
                    callerUserId,
                    Array.Empty<Guid>(),
                    DateTime.UtcNow,
                    CRM.Domain.Enums.CrmGrantEntityType.Account,
                    ct
                );
                if (!canView)
                {
                    return Error.NotFound("CRM_ACCOUNT_NOT_FOUND", "Account not found.");
                }
            }

            var accountRestrictedFields =
                _restrictedFieldsResolver is not null && !_currentUser.IsSystemProtectedUser
                    ? await _restrictedFieldsResolver.GetRestrictedFieldsAsync("crm.accounts", ct)
                    : null;

            await _idempotencyStore!.UpdateReplayAsync(receipt.Id, DateTime.UtcNow, ct);
            var summary = await ResolveContactSummaryAsync(
                existingAccount.CanonicalContactId,
                request.OrganizationNameEn,
                request.OrganizationNameAr,
                ct
            );
            return CrmAccountDtoMapper.MapToDto(
                existingAccount,
                _idEncryption,
                summary,
                0,
                0,
                isReplay: true,
                restrictedFields: accountRestrictedFields
            );
        }

        var snapshot = CrmIdempotencyHelper.TryDeserializeSnapshot<CrmAccountDto>(
            receipt.ResponsePayloadJson
        );
        if (snapshot is not null)
        {
            var accountRestrictedFields =
                _restrictedFieldsResolver is not null && !_currentUser.IsSystemProtectedUser
                    ? await _restrictedFieldsResolver.GetRestrictedFieldsAsync("crm.accounts", ct)
                    : null;
            await _idempotencyStore!.UpdateReplayAsync(receipt.Id, DateTime.UtcNow, ct);
            var masked = receipt.TargetEntityId.HasValue
                ? CrmAccountFlsHelper.ApplyDtoMask(
                    snapshot,
                    receipt.TargetEntityId.Value,
                    accountRestrictedFields
                )
                : snapshot;
            return masked with { IsReplay = true };
        }

        return Error.NotFound("CRM_ACCOUNT_NOT_FOUND", "Account not found.");
    }

    private async Task<CrmContactMaskedSummaryDto?> ResolveContactSummaryAsync(
        Guid canonicalContactId,
        string? fallbackNameEn,
        string? fallbackNameAr,
        CancellationToken ct
    )
    {
        CrmContactMaskedSummaryDto? contactSummary = null;
        try
        {
            contactSummary = await _contactReadService.GetContactSummaryAsync(canonicalContactId, ct);
        }
        catch
        { /* Graceful fallback */
        }

        if (contactSummary == null && !string.IsNullOrWhiteSpace(fallbackNameEn))
        {
            contactSummary = new CrmContactMaskedSummaryDto(
                canonicalContactId,
                fallbackNameEn.Trim(),
                fallbackNameAr?.Trim(),
                "Organization",
                true
            );
        }

        return contactSummary;
    }
}
