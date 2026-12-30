using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Common;
using CRM.Application.DTOs.Contacts;
using CRM.Application.Mapping;
using CRM.Domain.Entities;

namespace CRM.Application.Commands.Contacts;

/// <summary>
/// Auxiliary mapping and replay helpers for <see cref="UpdateContactCommandHandler"/>.
/// </summary>
public sealed partial class UpdateContactCommandHandler
{
    private async Task<CrmContactDto> BuildContactDtoAsync(
        CrmPersonContactRef contact,
        CancellationToken ct
    )
    {
        CrmContactMaskedSummaryDto? personSummary = null;
        CrmContactMaskedSummaryDto? accountSummary = null;
        string? email = null;
        string? phone = null;
        try
        {
            personSummary = await _contactReadService.GetContactSummaryAsync(contact.PersonContactId, ct);
            var contactPoints = await _contactReadService.GetContactPointsAsync(
                contact.PersonContactId,
                ct
            );
            email = contactPoints
                .FirstOrDefault(cp => cp.Kind.Equals("Email", StringComparison.OrdinalIgnoreCase))
                ?.Value;
            phone = contactPoints
                .FirstOrDefault(cp => cp.Kind.Equals("Phone", StringComparison.OrdinalIgnoreCase))
                ?.Value;

            if (contact.PrimaryAccountId.HasValue)
            {
                var acc = await _accountRepository.GetByIdAsync(contact.PrimaryAccountId.Value, ct);
                if (acc != null)
                {
                    accountSummary = await _contactReadService.GetContactSummaryAsync(acc.CanonicalContactId, ct);
                }
            }
        }
        catch
        {
            // Graceful fallback
        }

        return CrmContactDtoMapper.MapToDto(
            contact,
            _idEncryption,
            personSummary,
            accountSummary,
            email,
            phone
        );
    }

    private async Task<Result<CrmContactDto>> RehydrateReplayResponseAsync(
        CrmIdempotencyReceipt receipt,
        Guid fallbackContactId,
        CancellationToken ct
    )
    {
        if (_idempotencyStore is not null)
        {
            await _idempotencyStore.UpdateReplayAsync(receipt.Id, DateTime.UtcNow, ct);
        }

        var cachedDto = CrmIdempotencyHelper.TryDeserializeSnapshot<CrmContactDto>(
            receipt.ResponsePayloadJson
        );
        if (cachedDto is not null)
        {
            return Result.Replay(cachedDto);
        }

        var targetId = receipt.TargetEntityId ?? fallbackContactId;
        var existingContact = await _contactRepository.GetByIdWithTrackingAsync(targetId, ct);
        if (existingContact is not null)
        {
            return Result.Replay(await BuildContactDtoAsync(existingContact, ct));
        }

        return Error.NotFound(
            "CRM_CONTACT_NOT_FOUND",
            "The specified commercial contact does not exist."
        );
    }

    private static string ComputePayloadHash(Guid contactId, UpdateContactCommand request)
    {
        var raw = string.Join(
            "|",
            contactId.ToString("N"),
            request.PrimaryAccountId?.Trim() ?? string.Empty,
            request.JobTitleSnapshot?.Trim() ?? string.Empty,
            request.DepartmentName?.Trim() ?? string.Empty,
            request.CommercialNotes?.Trim() ?? string.Empty,
            request.OwnerUserId?.Trim() ?? string.Empty,
            request.OwnerTeamId?.Trim() ?? string.Empty
        );

        return CrmIdempotencyHelper.ComputeSha256(raw);
    }
}
