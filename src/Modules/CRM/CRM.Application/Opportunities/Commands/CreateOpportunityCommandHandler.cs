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

public sealed class CreateOpportunityCommandHandler : IRequestHandler<CreateOpportunityCommand, Result<CrmOpportunityDto>>
{
    private const string OperationKey = "crm.opportunities.create";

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

    public CreateOpportunityCommandHandler(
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

    public async Task<Result<CrmOpportunityDto>> Handle(CreateOpportunityCommand request, CancellationToken ct)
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

        if (!_currentUser.IsSystemProtectedAdmin && !_currentUser.HasPermission("crm.opportunities.create"))
        {
            return Error.Forbidden("CRM_FORBIDDEN", "Missing required permission: crm.opportunities.create.");
        }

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
            return await ReplayFromReceiptAsync(existingReceipt, payloadHash, tenantId.Value, callerUserId.Value, ct);
        }

        if (request.EstimatedAmount < 0m)
        {
            return Error.Validation("CRM_VALIDATION_FAILED", "Estimated amount cannot be negative.");
        }

        var pipeline = await _pipelineRepository.EnsureDefaultPipelineAsync(ct);
        var hasExplicitTargetStage = !string.IsNullOrWhiteSpace(request.TargetStageKey);
        var targetStageKey = hasExplicitTargetStage
            ? request.TargetStageKey!.Trim()
            : "default.discovery";

        if (targetStageKey is "default.closed_won" or "default.closed_lost")
        {
            return Error.Validation("CRM_STAGE_TERMINAL_USE_CLOSE_ENDPOINT", "Closed Won and Closed Lost are terminal outcomes, not active stages.");
        }

        var stage = hasExplicitTargetStage
            ? pipeline.Stages.FirstOrDefault(s => s.StageKey == targetStageKey)
            : (pipeline.Stages.FirstOrDefault(s => s.StageKey == targetStageKey)
               ?? pipeline.Stages.OrderBy(s => s.SortOrder).FirstOrDefault());

        if (stage == null)
        {
            return Error.Validation("CRM_VALIDATION_FAILED", $"Stage '{targetStageKey}' not found in default pipeline.");
        }

        Guid? partyId = null;
        if (!string.IsNullOrWhiteSpace(request.PartyId))
        {
            var decryptedParty = _idEncryption.TryDecrypt(request.PartyId);
            if (decryptedParty.HasValue && decryptedParty.Value != Guid.Empty)
            {
                partyId = decryptedParty.Value;
            }
        }

        Guid? accountId = null;
        if (!string.IsNullOrWhiteSpace(request.AccountId))
        {
            var decryptedAcc = _idEncryption.TryDecrypt(request.AccountId);
            if (decryptedAcc.HasValue && decryptedAcc.Value != Guid.Empty)
            {
                accountId = decryptedAcc.Value;
                var accountRef = await _accountPartyRefRepository.GetByIdAsync(accountId.Value, ct);
                if (accountRef != null && accountRef.TenantId == tenantId.Value && !partyId.HasValue)
                {
                    partyId = accountRef.PartyId;
                }
            }
        }

        // PD-1 Non-Bypassable Party Gate:
        var proposalStage = pipeline.Stages.FirstOrDefault(s => s.StageKey == "default.proposal");
        if (proposalStage != null && stage.SortOrder >= proposalStage.SortOrder)
        {
            if (!partyId.HasValue)
            {
                return Error.Validation("CRM_OPPORTUNITY_PARTY_REQUIRED", "A verified canonical Party must be linked before advancing to Proposal, closing Won, or requesting fulfillment.");
            }
        }

        // Enforce configured RequiredExitFieldsJson on any prior stages traversed when creating directly past the initial stage
        var priorStages = pipeline.Stages
            .Where(s => s.SortOrder < stage.SortOrder && !string.IsNullOrWhiteSpace(s.RequiredExitFieldsJson))
            .OrderBy(s => s.SortOrder);

        foreach (var priorStage in priorStages)
        {
            try
            {
                var exitFields = JsonSerializer.Deserialize<List<string>>(priorStage.RequiredExitFieldsJson!);
                if (exitFields is { Count: > 0 })
                {
                    foreach (var field in exitFields)
                    {
                        if (string.Equals(field, "partyId", StringComparison.OrdinalIgnoreCase) && !partyId.HasValue)
                        {
                            return Error.Validation("CRM_OPPORTUNITY_PARTY_REQUIRED", $"A verified Account or Contact must be linked before exiting stage '{priorStage.LabelEn}'.");
                        }

                        if (string.Equals(field, "estimatedAmount", StringComparison.OrdinalIgnoreCase) && request.EstimatedAmount <= 0m)
                        {
                            return Error.Validation("CRM_STAGE_EXIT_FIELD_REQUIRED", $"Estimated Deal Amount is required before exiting stage '{priorStage.LabelEn}'.");
                        }

                        if (string.Equals(field, "targetCloseDate", StringComparison.OrdinalIgnoreCase) && !request.TargetCloseDate.HasValue)
                        {
                            return Error.Validation("CRM_STAGE_EXIT_FIELD_REQUIRED", $"Target Close Date is required before exiting stage '{priorStage.LabelEn}'.");
                        }

                        if (string.Equals(field, "primaryContactRole", StringComparison.OrdinalIgnoreCase))
                        {
                            return Error.Validation("CRM_STAGE_EXIT_FIELD_REQUIRED", $"Primary Contact Role is required before exiting stage '{priorStage.LabelEn}'.");
                        }

                        if (string.Equals(field, "solutionFitConfirmed", StringComparison.OrdinalIgnoreCase))
                        {
                            return Error.Validation("CRM_STAGE_EXIT_FIELD_REQUIRED", $"Solution Fit Confirmed is required before exiting stage '{priorStage.LabelEn}'.");
                        }
                    }
                }
            }
            catch (JsonException)
            {
                // Ignore malformed JSON in legacy stage rows
            }
        }

        Guid? leadId = null;
        if (!string.IsNullOrWhiteSpace(request.LeadId))
        {
            var decryptedLead = _idEncryption.TryDecrypt(request.LeadId);
            if (decryptedLead.HasValue && decryptedLead.Value != Guid.Empty)
            {
                leadId = decryptedLead.Value;
            }
        }

        var ownerUserId = callerUserId.Value;
        if (!string.IsNullOrWhiteSpace(request.OwnerUserId))
        {
            var decryptedOwner = _idEncryption.TryDecrypt(request.OwnerUserId);
            if (decryptedOwner.HasValue && decryptedOwner.Value != Guid.Empty)
            {
                ownerUserId = decryptedOwner.Value;
            }
        }

        Guid? ownerTeamId = null;
        if (!string.IsNullOrWhiteSpace(request.OwnerTeamId))
        {
            var decryptedTeam = _idEncryption.TryDecrypt(request.OwnerTeamId);
            if (decryptedTeam.HasValue && decryptedTeam.Value != Guid.Empty)
            {
                ownerTeamId = decryptedTeam.Value;
            }
        }

        var opportunityId = Guid.NewGuid();
        var opportunity = new CrmOpportunity
        {
            Id = opportunityId,
            TenantId = tenantId.Value,
            Title = request.Title.Trim(),
            LeadId = leadId,
            AccountId = accountId,
            PartyId = partyId,
            PipelineId = pipeline.Id,
            StageId = stage.Id,
            StageKey = stage.StageKey,
            StageLabelEnSnapshot = stage.LabelEn,
            StageLabelArSnapshot = stage.LabelAr,
            PipelineVersionSnapshot = 1,
            OwnerUserId = ownerUserId,
            OwnerTeamId = ownerTeamId,
            DealKind = request.DealKind,
            EstimatedAmount = request.EstimatedAmount,
            CurrencyCode = request.CurrencyCode.Trim().ToUpperInvariant(),
            TargetCloseDate = request.TargetCloseDate,
            Status = OpportunityStatus.Open,
            DirectCreateSource = request.DirectCreateSource?.Trim() ?? "ManualDirect",
            DirectCreateRationale = request.DirectCreateRationale?.Trim(),
            RowVersion = Guid.NewGuid().ToByteArray()
        };

        var history = new CrmOpportunityStageHistory
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            OpportunityId = opportunityId,
            PipelineId = pipeline.Id,
            PipelineVersion = 1,
            FromStageKey = null,
            ToStageKey = stage.StageKey,
            FromStageLabelEnSnapshot = null,
            FromStageLabelArSnapshot = null,
            ToStageLabelEnSnapshot = stage.LabelEn,
            ToStageLabelArSnapshot = stage.LabelAr,
            FromStatus = OpportunityStatus.Open,
            ToStatus = OpportunityStatus.Open,
            TransitionKind = OpportunityStageTransitionKind.Created,
            UsedStageOverride = false,
            ActorUserId = callerUserId.Value,
            OccurredAtUtc = DateTime.UtcNow
        };

        if (partyId.HasValue)
        {
            var hasOppCorrelation = await _correlationRepository.ExistsAsync(
                "crm.opportunity",
                opportunity.Id,
                partyId.Value,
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
                    PartyId = partyId.Value,
                    CorrelationKind = "OpportunityPartyLink",
                    CorrelatedAtUtc = DateTime.UtcNow
                };
                await _correlationRepository.AddAsync(oppCorrelation, ct);
            }
        }

        await _opportunityRepository.AddAsync(opportunity, ct);
        _opportunityRepository.AddStageHistory(history);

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
            StatusCode = 201,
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
            winningReceipt => ReplayFromReceiptAsync(winningReceipt, payloadHash, tenantId.Value, callerUserId.Value, ct),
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
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct)
    {
        if (!CrmIdempotencyHelper.HashesMatch(existingReceipt.PayloadHash, payloadHash))
        {
            return CrmIdempotencyHelper.PayloadMismatchError();
        }

        if (!existingReceipt.TargetEntityId.HasValue)
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        var cachedOpportunity = await _opportunityRepository.GetByIdAsync(existingReceipt.TargetEntityId.Value, ct);
        if (cachedOpportunity == null || cachedOpportunity.IsDeleted || cachedOpportunity.TenantId != tenantId)
        {
            return Error.NotFound("NotFound", "Opportunity was not found.");
        }

        var canViewCached = await _visibilityPolicy.CanViewRecordAsync(
            cachedOpportunity,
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
        return CrmOpportunityDtoMapper.MapToDto(cachedOpportunity, replayRestricted, _idEncryption, isReplay: true);
    }

    private static string ComputePayloadHash(CreateOpportunityCommand request)
    {
        var canonical = new
        {
            Title = request.Title.Trim(),
            request.EstimatedAmount,
            CurrencyCode = request.CurrencyCode.Trim().ToUpperInvariant(),
            TargetStageKey = request.TargetStageKey?.Trim(),
            request.TargetCloseDate,
            DealKind = request.DealKind.ToString(),
            request.PartyId,
            request.AccountId,
            request.LeadId,
            request.OwnerUserId,
            request.OwnerTeamId,
            DirectCreateSource = request.DirectCreateSource?.Trim(),
            DirectCreateRationale = request.DirectCreateRationale?.Trim()
        };
        var json = JsonSerializer.Serialize(canonical);
        return CrmIdempotencyHelper.ComputeSha256(json);
    }
}
