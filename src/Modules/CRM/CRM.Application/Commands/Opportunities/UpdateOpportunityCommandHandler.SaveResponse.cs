using Core.Application.Common;
using CRM.Application.Common;
using CRM.Application.DTOs.Opportunities;
using CRM.Application.Mapping;
using CRM.Domain.Entities;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Account/contact link resolution and response persistence helpers for <see cref="UpdateOpportunityCommandHandler"/>.
/// </summary>
public sealed partial class UpdateOpportunityCommandHandler
{
    private async Task<(
        Guid? AccountId,
        Guid? CanonicalContactId,
        Error? Error
    )> ResolveAccountAndContactLinksAsync(
        UpdateOpportunityCommand request,
        CrmOpportunity opportunity,
        bool requiresContactInCurrentStage,
        Guid tenantId,
        CancellationToken ct
    )
    {
        Guid? newContactId = opportunity.CanonicalContactId;
        if (request.CanonicalContactId != null)
        {
            if (string.IsNullOrWhiteSpace(request.CanonicalContactId))
            {
                if (requiresContactInCurrentStage)
                {
                    return (
                        null,
                        null,
                        Error.Validation(
                            "CRM_OPPORTUNITY_CONTACT_REQUIRED",
                            "Cannot remove Customer Account or Contact link once an opportunity has reached a stage requiring a verified Customer Account or Contact."
                        )
                    );
                }
                newContactId = null;
            }
            else
            {
                var decryptedContact = _idEncryption.TryDecrypt(request.CanonicalContactId);
                if (!decryptedContact.HasValue || decryptedContact.Value == Guid.Empty)
                {
                    return (
                        null,
                        null,
                        Error.Validation(
                            "CRM_INVALID_CONTACT_ID",
                            "The specified contact ID is invalid."
                        )
                    );
                }

                if (_contactReadService != null)
                {
                    var verifiedContact =
                        await CRM.Application.Common.CrmReferenceValidationHelper.ResolveTenantContactAsync(
                            tenantId,
                            decryptedContact.Value,
                            _contactReadService,
                            _accountContactRefRepository,
                            null,
                            ct
                        );
                    if (verifiedContact.IsFailure)
                    {
                        return (null, null, verifiedContact.Error);
                    }
                    newContactId = verifiedContact.Value;
                }
                else
                {
                    newContactId = decryptedContact.Value;
                }
            }
        }

        Guid? newAccountId = opportunity.AccountId;
        if (request.AccountId != null)
        {
            if (string.IsNullOrWhiteSpace(request.AccountId))
            {
                if (requiresContactInCurrentStage && opportunity.AccountId.HasValue)
                {
                    return (
                        null,
                        null,
                        Error.Validation(
                            "CRM_OPPORTUNITY_CONTACT_REQUIRED",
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

                var accountRef = await _accountContactRefRepository.GetByIdAsync(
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
                if (!newContactId.HasValue && accountRef.CanonicalContactId != Guid.Empty)
                {
                    newContactId = accountRef.CanonicalContactId;
                }
            }
        }

        return (newAccountId, newContactId, null);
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

    private async Task EnsureOpportunityContactCorrelationIfMissingAsync(
        Guid tenantId,
        Guid opportunityId,
        Guid? canonicalContactId,
        CancellationToken ct
    )
    {
        if (!canonicalContactId.HasValue)
        {
            return;
        }

        var hasOppCorrelation = await _correlationRepository.ExistsAsync(
            "crm.opportunity",
            opportunityId,
            canonicalContactId.Value,
            "OpportunityContactLink",
            ct
        );

        if (!hasOppCorrelation)
        {
            var oppCorrelation = new CrmContactOperationCorrelation
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                CrmEntityType = "crm.opportunity",
                CrmEntityId = opportunityId,
                CanonicalContactId = canonicalContactId.Value,
                CorrelationKind = "OpportunityContactLink",
                CorrelatedAtUtc = DateTime.UtcNow,
            };
            await _correlationRepository.AddAsync(oppCorrelation, ct);
        }
    }
}
