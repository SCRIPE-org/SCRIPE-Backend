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
    private async Task<(
        Guid? AccountId,
        Guid? PartyId,
        Error? Error
    )> ResolveAccountAndPartyLinksAsync(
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
                if (!decryptedParty.HasValue || decryptedParty.Value == Guid.Empty)
                {
                    return (
                        null,
                        null,
                        Error.Validation(
                            "CRM_INVALID_PARTY_ID",
                            "The specified party ID is invalid."
                        )
                    );
                }

                if (_partyReadService != null)
                {
                    var verifiedParty =
                        await CRM.Application.Common.CrmReferenceValidationHelper.ResolveTenantPartyAsync(
                            tenantId,
                            decryptedParty.Value,
                            _partyReadService,
                            _accountPartyRefRepository,
                            null,
                            ct
                        );
                    if (verifiedParty.IsFailure)
                    {
                        return (null, null, verifiedParty.Error);
                    }
                    newPartyId = verifiedParty.Value;
                }
                else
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
                if (!decryptedAcc.HasValue || decryptedAcc.Value == Guid.Empty)
                {
                    return (
                        null,
                        null,
                        Error.Validation(
                            "CRM_INVALID_ACCOUNT_ID",
                            "The specified account ID is invalid."
                        )
                    );
                }

                var accountRef = await _accountPartyRefRepository.GetByIdAsync(
                    decryptedAcc.Value,
                    ct
                );
                if (accountRef == null || accountRef.IsDeleted || accountRef.TenantId != tenantId)
                {
                    return (
                        null,
                        null,
                        Error.Validation(
                            "CRM_INVALID_ACCOUNT_ID",
                            "The specified customer account was not found in the active workspace."
                        )
                    );
                }

                newAccountId = accountRef.Id;
                if (!newPartyId.HasValue && accountRef.PartyId != Guid.Empty)
                {
                    newPartyId = accountRef.PartyId;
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

    private async Task EnsureOpportunityPartyCorrelationIfMissingAsync(
        Guid tenantId,
        Guid opportunityId,
        Guid? partyId,
        CancellationToken ct
    )
    {
        if (!partyId.HasValue)
        {
            return;
        }

        var hasOppCorrelation = await _correlationRepository.ExistsAsync(
            "crm.opportunity",
            opportunityId,
            partyId.Value,
            "OpportunityPartyLink",
            ct
        );

        if (!hasOppCorrelation)
        {
            var oppCorrelation = new CrmPartyOperationCorrelation
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                CrmEntityType = "crm.opportunity",
                CrmEntityId = opportunityId,
                PartyId = partyId.Value,
                CorrelationKind = "OpportunityPartyLink",
                CorrelatedAtUtc = DateTime.UtcNow,
            };
            await _correlationRepository.AddAsync(oppCorrelation, ct);
        }
    }
}
