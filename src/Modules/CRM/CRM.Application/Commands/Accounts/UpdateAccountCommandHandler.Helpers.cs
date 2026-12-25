using AstraFlow.Mediator;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Common;
using CRM.Application.DTOs.Accounts;
using CRM.Application.Mapping;
using CRM.Domain.Entities;

namespace CRM.Application.Commands.Accounts;

/// <summary>
/// Helper and replay methods for <see cref="UpdateAccountCommandHandler"/>.
/// </summary>
public sealed partial class UpdateAccountCommandHandler
{
    private async Task<Result<CrmAccountDto>> RehydrateReplayResponseAsync(
        CrmIdempotencyReceipt receipt,
        Guid fallbackAccountId,
        CancellationToken ct
    )
    {
        if (_idempotencyStore is not null)
        {
            await _idempotencyStore.UpdateReplayAsync(receipt.Id, DateTime.UtcNow, ct);
        }

        var accountRestrictedFields =
            _restrictedFieldsResolver is not null && !_currentUser.IsSystemProtectedAdmin
                ? await _restrictedFieldsResolver.GetRestrictedFieldsAsync("crm.accounts", ct)
                : null;

        var cachedDto = CrmIdempotencyHelper.TryDeserializeSnapshot<CrmAccountDto>(
            receipt.ResponsePayloadJson
        );
        if (cachedDto is not null)
        {
            var replayTargetId = receipt.TargetEntityId ?? fallbackAccountId;
            return Result.Replay(
                CrmAccountFlsHelper.ApplyDtoMask(cachedDto, replayTargetId, accountRestrictedFields)
            );
        }

        var targetId = receipt.TargetEntityId ?? fallbackAccountId;
        var existingAccount = await _accountRepository.GetByIdWithTrackingAsync(targetId, ct);
        if (existingAccount is not null)
        {
            CrmContactMaskedSummaryDto? partySummary = null;
            try
            {
                partySummary = await _partyReadService.GetContactSummaryAsync(
                    existingAccount.PartyId,
                    ct
                );
            }
            catch
            {
                // Graceful fallback
            }

            return Result.Replay(
                CrmAccountDtoMapper.MapToDto(
                    existingAccount,
                    _idEncryption,
                    partySummary,
                    0,
                    0,
                    isReplay: true,
                    restrictedFields: accountRestrictedFields
                )
            );
        }

        return Error.NotFound(
            "CRM_ACCOUNT_NOT_FOUND",
            "The specified commercial account does not exist."
        );
    }

    private static string ComputePayloadHash(Guid accountId, UpdateAccountCommand request)
    {
        var raw = string.Join(
            "|",
            accountId.ToString("N"),
            request.CommercialTierCode?.Trim() ?? string.Empty,
            request.PreferredCurrencyCode?.Trim().ToUpperInvariant() ?? string.Empty,
            request.CommercialNotes?.Trim() ?? string.Empty,
            request.OwnerUserId?.Trim() ?? string.Empty,
            request.OwnerTeamId?.Trim() ?? string.Empty
        );

        return CrmIdempotencyHelper.ComputeSha256(raw);
    }
}
