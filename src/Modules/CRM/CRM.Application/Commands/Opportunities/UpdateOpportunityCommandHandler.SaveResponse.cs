using Core.Application.Common;
using CRM.Application.Common;
using CRM.Application.DTOs.Opportunities;
using CRM.Application.Mapping;
using CRM.Domain.Entities;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Account/party link resolution and response persistence helpers for <see cref="UpdateOpportunityCommandHandler"/>.
/// </summary>
public sealed partial class UpdateOpportunityCommandHandler
{
    private async Task<(Guid? AccountId, Guid? PartyId, Error? Error)> ResolveAccountAndPartyLinksAsync(
        UpdateOpportunityCommand request,
        CrmOpportunity opportunity,
        bool requiresPartyInCurrentStage,
        Guid tenantId,
        CancellationToken ct
    )
    {
        Guid? newPartyId = opportunity.PartyId;
        if (request.PartyId != null)
        {
            if (string.IsNullOrWhiteSpace(request.PartyId))
            {
                if (requiresPartyInCurrentStage)
                {
                    return (
                        null,
                        null,
                        Error.Validation(
                            "CRM_OPPORTUNITY_PARTY_REQUIRED",
                            "Cannot remove Customer Account or Contact link once an opportunity has reached a stage requiring a verified Customer Account or Contact."
                        )
                    );
                }
                newPartyId = null;
            }
            else
            {
                var decryptedParty = _idEncryption.TryDecrypt(request.PartyId);
                if (decryptedParty.HasValue && decryptedParty.Value != Guid.Empty)
                {
                    newPartyId = decryptedParty.Value;
                }
            }
        }

        Guid? newAccountId = opportunity.AccountId;
        if (request.AccountId != null)
        {
            if (string.IsNullOrWhiteSpace(request.AccountId))
            {
                if (requiresPartyInCurrentStage && opportunity.AccountId.HasValue)
                {
                    return (
                        null,
                        null,
                        Error.Validation(
                            "CRM_OPPORTUNITY_PARTY_REQUIRED",
                            "Cannot remove Account link once an opportunity has reached a stage requiring a verified Customer Account or Contact."
                        )
                    );
                }
                newAccountId = null;
            }
            else
            {
                var decryptedAcc = _idEncryption.TryDecrypt(request.AccountId);
                if (decryptedAcc.HasValue && decryptedAcc.Value != Guid.Empty)
                {
                    newAccountId = decryptedAcc.Value;
                    var accountRef = await _accountPartyRefRepository.GetByIdAsync(
                        newAccountId.Value,
                        ct
                    );
                    if (
                        accountRef != null
                        && accountRef.TenantId == tenantId
                        && !newPartyId.HasValue
                    )
                    {
                        newPartyId = accountRef.PartyId;
                    }
                }
            }
        }

        return (newAccountId, newPartyId, null);
    }

    private async Task<Result<CrmOpportunityDto>> FinalizeUpdateResponseAsync(
        CrmOpportunity opportunity,
        Guid opportunityId,
        Guid tenantId,
        Guid callerUserId,
        string idempotencyKeyHash,
        string payloadHash,
        CancellationToken ct
    )
    {
        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.opportunities",
            ct
        );
        var dto = CrmOpportunityDtoMapper.MapToDto(
            opportunity,
            restrictedFields,
            _idEncryption,
            isReplay: false
        );

        var receipt = new CrmIdempotencyReceipt
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            OperationKey = OperationKey,
            IdempotencyKeyHash = idempotencyKeyHash,
            PayloadHash = payloadHash,
            TargetEntityId = opportunity.Id,
            StatusCode = 200,
            ResponsePayloadJson = CrmIdempotencyHelper.SerializeSnapshot(dto),
            ExpiresAtUtc = DateTime.UtcNow.AddDays(30),
        };

        _idempotencyStore.AddReceipt(receipt);

        var raceResult = await CrmIdempotencyHelper.SaveWithRaceRecoveryAsync(
            _unitOfWork,
            _idempotencyStore,
            tenantId,
            OperationKey,
            idempotencyKeyHash,
            payloadHash,
            winningReceipt =>
                ReplayFromReceiptAsync(
                    winningReceipt,
                    payloadHash,
                    opportunityId,
                    tenantId,
                    callerUserId,
                    ct
                ),
            ct
        );

        if (raceResult.HasValue)
        {
            return raceResult.Value;
        }

        return dto;
    }
}
