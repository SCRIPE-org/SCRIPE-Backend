using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Common;
using CRM.Application.DTOs.Contacts;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Contacts;

/// <summary>
/// Idempotent replay and DTO mapping helpers for <see cref="CreateContactCommandHandler"/>.
/// </summary>
public sealed partial class CreateContactCommandHandler
{
    private async Task<Result<CrmContactDto>> BuildReplayResponseAsync(
        CrmIdempotencyReceipt receipt,
        CreateContactCommand request,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct
    )
    {
        if (receipt.TargetEntityId.HasValue)
        {
            var existingContact = await _contactRepository.GetByIdAsync(
                receipt.TargetEntityId.Value,
                ct
            );
            if (
                existingContact is null
                || existingContact.TenantId != tenantId
                || existingContact.IsDeleted
            )
            {
                return Error.NotFound("CRM_CONTACT_NOT_FOUND", "Contact not found.");
            }

            if (_visibilityPolicy is not null)
            {
                var canView = await _visibilityPolicy.CanViewRecordAsync(
                    existingContact,
                    tenantId,
                    callerUserId,
                    Array.Empty<Guid>(),
                    DateTime.UtcNow,
                    CRM.Domain.Enums.CrmGrantEntityType.Contact,
                    ct
                );
                if (!canView)
                {
                    return Error.NotFound("CRM_CONTACT_NOT_FOUND", "Contact not found.");
                }
            }

            await _idempotencyStore!.UpdateReplayAsync(receipt.Id, DateTime.UtcNow, ct);
            return await MapContactToDtoAsync(existingContact, null, request, isReplay: true, ct);
        }

        var snapshot = CrmIdempotencyHelper.TryDeserializeSnapshot<CrmContactDto>(
            receipt.ResponsePayloadJson
        );
        if (snapshot is not null)
        {
            await _idempotencyStore!.UpdateReplayAsync(receipt.Id, DateTime.UtcNow, ct);
            return snapshot with { IsReplay = true };
        }

        return Error.NotFound("CRM_CONTACT_NOT_FOUND", "Contact not found.");
    }

    private async Task<CrmContactDto> MapContactToDtoAsync(
        CrmContactPartyRef contact,
        CrmAccountPartyRef? linkedAccountRef,
        CreateContactCommand request,
        bool isReplay,
        CancellationToken ct
    )
    {
        CrmPartyMaskedSummaryDto? personSummary = null;
        CrmPartyMaskedSummaryDto? accountSummary = null;
        string? email = request.Email?.Trim();
        string? phone = request.Phone?.Trim();
        try
        {
            personSummary = await _partyReadService.GetPartySummaryAsync(contact.PersonPartyId, ct);
            var contactPoints = await _partyReadService.GetPartyContactPointsAsync(
                contact.PersonPartyId,
                ct
            );
            email =
                contactPoints
                    .FirstOrDefault(cp =>
                        cp.Kind.Equals("Email", StringComparison.OrdinalIgnoreCase)
                    )
                    ?.Value
                ?? email;
            phone =
                contactPoints
                    .FirstOrDefault(cp =>
                        cp.Kind.Equals("Phone", StringComparison.OrdinalIgnoreCase)
                    )
                    ?.Value
                ?? phone;

            if (contact.PrimaryAccountId.HasValue)
            {
                var acc =
                    linkedAccountRef
                    ?? await _accountRepository.GetByIdAsync(contact.PrimaryAccountId.Value, ct);
                if (acc != null)
                {
                    accountSummary = await _partyReadService.GetPartySummaryAsync(acc.PartyId, ct);
                }
            }
        }
        catch
        {
            // Graceful fallback
        }

        if (personSummary == null && !string.IsNullOrWhiteSpace(request.FullNameEn))
        {
            personSummary = new CrmPartyMaskedSummaryDto(
                contact.PersonPartyId,
                request.FullNameEn.Trim(),
                request.FullNameAr?.Trim(),
                "Person",
                true
            );
        }

        return CrmContactDtoMapper.MapToDto(
            contact,
            _idEncryption,
            personSummary,
            accountSummary,
            email,
            phone,
            isReplay
        );
    }
}
