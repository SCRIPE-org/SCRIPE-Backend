using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Common;
using CRM.Application.Opportunities.DTOs;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Opportunities.Commands;

public sealed class UpdateOpportunityCommandHandler : IRequestHandler<UpdateOpportunityCommand, Result<CrmOpportunityDto>>
{
    private const string OperationKey = "crm.opportunities.update";

    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICrmPipelineRepository _pipelineRepository;
    private readonly ICrmAccountPartyRefRepository _accountPartyRefRepository;
    private readonly ICrmPartyOperationCorrelationRepository _correlationRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICrmIdempotencyStore _idempotencyStore;
    private readonly ICurrentUser _currentUser;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;

    public UpdateOpportunityCommandHandler(
        ICrmOpportunityRepository opportunityRepository,
        ICrmPipelineRepository pipelineRepository,
        ICrmAccountPartyRefRepository accountPartyRefRepository,
        ICrmPartyOperationCorrelationRepository correlationRepository,
        ICRMUnitOfWork unitOfWork,
        ICrmIdempotencyStore idempotencyStore,
        ICurrentUser currentUser,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        IIdEncryptionService idEncryption,
        IRestrictedFieldsResolver restrictedFieldsResolver)
    {
        _opportunityRepository = opportunityRepository;
        _pipelineRepository = pipelineRepository;
        _accountPartyRefRepository = accountPartyRefRepository;
        _correlationRepository = correlationRepository;
        _unitOfWork = unitOfWork;
        _idempotencyStore = idempotencyStore;
        _currentUser = currentUser;
        _visibilityPolicy = visibilityPolicy;
        _idEncryption = idEncryption;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<CrmOpportunityDto>> Handle(UpdateOpportunityCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Forbidden("CRM_TENANT_CONTEXT_REQUIRED", "A valid tenant context is required.");
        }

        var callerUserId = _currentUser.Id;
        if (!callerUserId.HasValue || callerUserId.Value == Guid.Empty)
        {
            return Error.Unauthorized("NotAuthenticated", "An authenticated user context is required.");
        }

        if (!_currentUser.IsSystemProtectedAdmin && !_currentUser.HasPermission("crm.opportunities.update"))
        {
            return Error.Forbidden("CRM_FORBIDDEN", "Missing required permission: crm.opportunities.update.");
        }

        var decryptedId = _idEncryption.TryDecrypt(request.OpportunityId);
        if (!decryptedId.HasValue || decryptedId.Value == Guid.Empty)
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        var opportunityId = decryptedId.Value;

        if (string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            return Error.Validation("CRM_IDEMPOTENCY_KEY_REQUIRED", "Idempotency key is required.");
        }

        var idempotencyKey = request.IdempotencyKey.Trim();
        if (idempotencyKey.Length is < 8 or > 128)
        {
            return Error.Validation("CRM_IDEMPOTENCY_KEY_INVALID", "Idempotency key must be between 8 and 128 characters.");
        }

        var idempotencyKeyHash = CrmIdempotencyHelper.ComputeSha256(idempotencyKey);
        var payloadHash = ComputePayloadHash(request);

        var existingReceipt = await _idempotencyStore.GetReceiptAsync(
            tenantId.Value,
            OperationKey,
            idempotencyKeyHash,
            ct);

        if (existingReceipt != null)
        {
            return await ReplayFromReceiptAsync(existingReceipt, payloadHash, opportunityId, tenantId.Value, callerUserId.Value, ct);
        }

        var opportunity = await _opportunityRepository.GetByIdWithTrackingAsync(opportunityId, ct);
        if (opportunity == null || opportunity.IsDeleted || opportunity.TenantId != tenantId.Value)
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        var canView = await _visibilityPolicy.CanViewRecordAsync(
            opportunity,
            tenantId.Value,
            callerUserId.Value,
            Array.Empty<Guid>(),
            DateTime.UtcNow,
            CrmGrantEntityType.Opportunity,
            ct);

        if (!canView)
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        if (!string.IsNullOrWhiteSpace(request.ExpectedRowVersion))
        {
            var expectedVersion = request.ExpectedRowVersion.Trim();
            var currentVersion = opportunity.RowVersion != null ? Convert.ToBase64String(opportunity.RowVersion) : string.Empty;
            if (!string.Equals(expectedVersion, currentVersion, StringComparison.Ordinal))
            {
                return Error.Conflict("CRM_CONCURRENCY_CONFLICT", "The opportunity was modified by another operation.");
            }
        }

        if (opportunity.IsClosed)
        {
            return Error.Validation("CRM_OPPORTUNITY_CLOSED", "Cannot update a closed opportunity.");
        }

        if (string.IsNullOrWhiteSpace(request.Title))
        {
            return Error.Validation("CRM_VALIDATION_FAILED", "Title is required.");
        }

        if (request.EstimatedAmount < 0m)
        {
            return Error.Validation("CRM_VALIDATION_FAILED", "Estimated amount cannot be negative.");
        }

        var pipeline = await _pipelineRepository.GetByIdWithStagesAsync(opportunity.PipelineId, ct)
                       ?? await _pipelineRepository.EnsureDefaultPipelineAsync(ct);

        var proposalStage = pipeline.Stages.FirstOrDefault(s => s.StageKey == "default.proposal");
        var currentStage = pipeline.Stages.FirstOrDefault(s => s.StageKey == opportunity.StageKey);
        var isProposalOrLater = proposalStage != null && currentStage != null && currentStage.SortOrder >= proposalStage.SortOrder;

        var traversedExitFields = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (currentStage != null)
        {
            var priorStages = pipeline.Stages
                .Where(s => s.SortOrder < currentStage.SortOrder && !string.IsNullOrWhiteSpace(s.RequiredExitFieldsJson));
            foreach (var priorStage in priorStages)
            {
                try
                {
                    var fields = JsonSerializer.Deserialize<List<string>>(priorStage.RequiredExitFieldsJson!);
                    if (fields != null)
                    {
                        foreach (var f in fields)
                        {
                            if (!string.IsNullOrWhiteSpace(f))
                            {
                                traversedExitFields.Add(f.Trim());
                            }
                        }
                    }
                }
                catch (JsonException)
                {
                    // Ignore malformed legacy JSON
                }
            }
        }

        var requiresPartyInCurrentStage = isProposalOrLater
                                          || (currentStage?.RequiresVerifiedParty(proposalStage?.SortOrder ?? 4) ?? false)
                                          || traversedExitFields.Contains("partyId");

        Guid? newPartyId = opportunity.PartyId;
        if (request.PartyId != null)
        {
            if (string.IsNullOrWhiteSpace(request.PartyId))
            {
                if (requiresPartyInCurrentStage)
                {
                    return Error.Validation("CRM_OPPORTUNITY_PARTY_REQUIRED", "Cannot remove Party link once an opportunity has reached a stage requiring a verified Party.");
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
                    return Error.Validation("CRM_OPPORTUNITY_PARTY_REQUIRED", "Cannot remove Account link once an opportunity has reached a stage requiring a verified Party.");
                }
                newAccountId = null;
            }
            else
            {
                var decryptedAcc = _idEncryption.TryDecrypt(request.AccountId);
                if (decryptedAcc.HasValue && decryptedAcc.Value != Guid.Empty)
                {
                    newAccountId = decryptedAcc.Value;
                    var accountRef = await _accountPartyRefRepository.GetByIdAsync(newAccountId.Value, ct);
                    if (accountRef != null && accountRef.TenantId == tenantId.Value && !newPartyId.HasValue)
                    {
                        newPartyId = accountRef.PartyId;
                    }
                }
            }
        }

        if (traversedExitFields.Contains("estimatedAmount") && request.EstimatedAmount <= 0m)
        {
            return Error.Validation("CRM_STAGE_EXIT_FIELD_REQUIRED", "Estimated Deal Amount (> 0) cannot be cleared after exiting a stage that requires it.");
        }

        if (traversedExitFields.Contains("targetCloseDate") && !request.TargetCloseDate.HasValue)
        {
            return Error.Validation("CRM_STAGE_EXIT_FIELD_REQUIRED", "Target Close Date cannot be cleared after exiting a stage that requires it.");
        }

        opportunity.Title = request.Title.Trim();
        opportunity.EstimatedAmount = request.EstimatedAmount;
        opportunity.CurrencyCode = request.CurrencyCode.Trim().ToUpperInvariant();
        opportunity.TargetCloseDate = request.TargetCloseDate;
        opportunity.DealKind = request.DealKind;
        opportunity.AccountId = newAccountId;
        opportunity.PartyId = newPartyId;
        opportunity.AdvanceRowVersion();

        if (newPartyId.HasValue)
        {
            var hasOppCorrelation = await _correlationRepository.ExistsAsync(
                "crm.opportunity",
                opportunity.Id,
                newPartyId.Value,
                "OpportunityPartyLink",
                ct);

            if (!hasOppCorrelation)
            {
                var oppCorrelation = new CrmPartyOperationCorrelation
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId.Value,
                    CrmEntityType = "crm.opportunity",
                    CrmEntityId = opportunity.Id,
                    PartyId = newPartyId.Value,
                    CorrelationKind = "OpportunityPartyLink",
                    CorrelatedAtUtc = DateTime.UtcNow
                };
                await _correlationRepository.AddAsync(oppCorrelation, ct);
            }
        }

        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync("crm.opportunities", ct);
        var dto = CrmOpportunityDtoMapper.MapToDto(opportunity, restrictedFields, _idEncryption, isReplay: false);

        var receipt = new CrmIdempotencyReceipt
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            OperationKey = OperationKey,
            IdempotencyKeyHash = idempotencyKeyHash,
            PayloadHash = payloadHash,
            TargetEntityId = opportunity.Id,
            StatusCode = 200,
            ResponsePayloadJson = CrmIdempotencyHelper.SerializeSnapshot(dto),
            ExpiresAtUtc = DateTime.UtcNow.AddDays(30)
        };

        _idempotencyStore.AddReceipt(receipt);

        var raceResult = await CrmIdempotencyHelper.SaveWithRaceRecoveryAsync(
            _unitOfWork,
            _idempotencyStore,
            tenantId.Value,
            OperationKey,
            idempotencyKeyHash,
            payloadHash,
            winningReceipt => ReplayFromReceiptAsync(winningReceipt, payloadHash, opportunityId, tenantId.Value, callerUserId.Value, ct),
            ct);

        if (raceResult.HasValue)
        {
            return raceResult.Value;
        }

        return dto;
    }

    private async Task<Result<CrmOpportunityDto>> ReplayFromReceiptAsync(
        CrmIdempotencyReceipt existingReceipt,
        string payloadHash,
        Guid opportunityId,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct)
    {
        if (!CrmIdempotencyHelper.HashesMatch(existingReceipt.PayloadHash, payloadHash))
        {
            return CrmIdempotencyHelper.PayloadMismatchError();
        }

        var cached = await _opportunityRepository.GetByIdAsync(opportunityId, ct);
        if (cached == null || cached.IsDeleted || cached.TenantId != tenantId)
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        var canViewCached = await _visibilityPolicy.CanViewRecordAsync(
            cached,
            tenantId,
            callerUserId,
            Array.Empty<Guid>(),
            DateTime.UtcNow,
            CrmGrantEntityType.Opportunity,
            ct);

        if (!canViewCached)
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        await _idempotencyStore.UpdateReplayAsync(existingReceipt.Id, DateTime.UtcNow, ct);
        var replayRestricted = await _restrictedFieldsResolver.GetRestrictedFieldsAsync("crm.opportunities", ct);
        return CrmOpportunityDtoMapper.MapToDto(cached, replayRestricted, _idEncryption, isReplay: true);
    }

    private static string ComputePayloadHash(UpdateOpportunityCommand request)
    {
        var canonical = new
        {
            request.OpportunityId,
            Title = request.Title.Trim(),
            request.EstimatedAmount,
            CurrencyCode = request.CurrencyCode.Trim().ToUpperInvariant(),
            request.TargetCloseDate,
            DealKind = request.DealKind.ToString(),
            request.AccountId,
            request.PartyId
        };
        var json = JsonSerializer.Serialize(canonical);
        return CrmIdempotencyHelper.ComputeSha256(json);
    }
}
