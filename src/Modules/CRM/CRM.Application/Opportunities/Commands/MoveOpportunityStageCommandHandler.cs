using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Opportunities.DTOs;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Opportunities.Commands;

public sealed class MoveOpportunityStageCommandHandler : IRequestHandler<MoveOpportunityStageCommand, Result<CrmOpportunityDto>>
{
    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICrmPipelineRepository _pipelineRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICrmIdempotencyStore _idempotencyStore;
    private readonly ICurrentUser _currentUser;
    private readonly ICrmRecordVisibilityPolicy _visibilityPolicy;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;

    public MoveOpportunityStageCommandHandler(
        ICrmOpportunityRepository opportunityRepository,
        ICrmPipelineRepository pipelineRepository,
        ICRMUnitOfWork unitOfWork,
        ICrmIdempotencyStore idempotencyStore,
        ICurrentUser currentUser,
        ICrmRecordVisibilityPolicy visibilityPolicy,
        IIdEncryptionService idEncryption,
        IRestrictedFieldsResolver restrictedFieldsResolver)
    {
        _opportunityRepository = opportunityRepository;
        _pipelineRepository = pipelineRepository;
        _unitOfWork = unitOfWork;
        _idempotencyStore = idempotencyStore;
        _currentUser = currentUser;
        _visibilityPolicy = visibilityPolicy;
        _idEncryption = idEncryption;
        _restrictedFieldsResolver = restrictedFieldsResolver;
    }

    public async Task<Result<CrmOpportunityDto>> Handle(MoveOpportunityStageCommand request, CancellationToken ct)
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

        if (!_currentUser.IsSystemProtectedAdmin && !_currentUser.HasPermission("crm.opportunities.stage"))
        {
            return Error.Forbidden("CRM_FORBIDDEN", "Missing required permission: crm.opportunities.stage.");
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
        var idempotencyKeyHash = ComputeSha256(idempotencyKey);
        var payloadHash = ComputePayloadHash(request);

        var existingReceipt = await _idempotencyStore.GetReceiptAsync(
            tenantId.Value,
            "crm.opportunities.stage",
            idempotencyKeyHash,
            ct);

        if (existingReceipt != null)
        {
            if (!string.Equals(existingReceipt.PayloadHash, payloadHash, StringComparison.OrdinalIgnoreCase))
            {
                return Error.Conflict("CRM_IDEMPOTENCY_KEY_PAYLOAD_MISMATCH", "An idempotency key collision with mismatched payload was detected.");
            }

            var cached = await _opportunityRepository.GetByIdAsync(opportunityId, ct);
            if (cached == null || cached.IsDeleted || cached.TenantId != tenantId.Value)
            {
                return Error.NotFound("NotFound", "Opportunity was not found.");
            }

            var canViewCached = await _visibilityPolicy.CanViewRecordAsync(
                cached,
                tenantId.Value,
                callerUserId.Value,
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
            return Error.Validation("CRM_OPPORTUNITY_CLOSED", "Cannot move stage on a closed opportunity.");
        }

        if (request.TargetStageKey is "default.closed_won" or "default.closed_lost")
        {
            return Error.Validation("CRM_STAGE_TERMINAL_USE_CLOSE_ENDPOINT", "Closed Won and Closed Lost are terminal outcomes, use the close endpoint.");
        }

        var pipeline = await _pipelineRepository.GetByIdWithStagesAsync(opportunity.PipelineId, ct)
                       ?? await _pipelineRepository.EnsureDefaultPipelineAsync(ct);

        var stages = pipeline.Stages.OrderBy(s => s.SortOrder).ToList();
        var targetStage = stages.FirstOrDefault(s => s.StageKey == request.TargetStageKey);
        if (targetStage == null)
        {
            return Error.Validation("CRM_VALIDATION_FAILED", $"Target stage '{request.TargetStageKey}' does not exist in pipeline.");
        }

        var currentStage = stages.FirstOrDefault(s => s.StageKey == opportunity.StageKey) ?? stages.FirstOrDefault();

        // PD-1 Non-Bypassable Party Gate:
        var proposalStage = stages.FirstOrDefault(s => s.StageKey == "default.proposal");
        if (proposalStage != null && targetStage.SortOrder >= proposalStage.SortOrder)
        {
            if (!opportunity.PartyId.HasValue)
            {
                return Error.Validation("CRM_OPPORTUNITY_PARTY_REQUIRED", "A verified canonical Party must be linked before advancing to Proposal, closing Won, or requesting fulfillment.");
            }
        }

        var idxCurrent = currentStage != null ? stages.IndexOf(currentStage) : 0;
        var idxTarget = stages.IndexOf(targetStage);
        var isAdjacentForward = (idxTarget == idxCurrent + 1);
        bool usedOverride = false;
        OpportunityStageTransitionKind transitionKind;

        if (isAdjacentForward)
        {
            transitionKind = OpportunityStageTransitionKind.AdjacentForward;
        }
        else
        {
            if (!_currentUser.IsSystemProtectedAdmin && !_currentUser.HasPermission("crm.opportunities.stage.override"))
            {
                return Error.Forbidden("CRM_STAGE_OVERRIDE_FORBIDDEN", "Skipping or moving stages backward requires the 'crm.opportunities.stage.override' permission.");
            }

            if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length < 5)
            {
                return Error.Validation("CRM_OVERRIDE_REASON_REQUIRED", "An audited reason of at least 5 characters is required for stage overrides.");
            }

            usedOverride = true;
            transitionKind = idxTarget > idxCurrent
                ? OpportunityStageTransitionKind.OverrideSkipForward
                : OpportunityStageTransitionKind.OverrideBackward;
        }

        var history = new CrmOpportunityStageHistory
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            OpportunityId = opportunity.Id,
            PipelineId = pipeline.Id,
            PipelineVersion = 1,
            FromStageKey = opportunity.StageKey,
            ToStageKey = targetStage.StageKey,
            FromStageLabelEnSnapshot = opportunity.StageLabelEnSnapshot,
            FromStageLabelArSnapshot = opportunity.StageLabelArSnapshot,
            ToStageLabelEnSnapshot = targetStage.LabelEn,
            ToStageLabelArSnapshot = targetStage.LabelAr,
            FromStatus = OpportunityStatus.Open,
            ToStatus = OpportunityStatus.Open,
            TransitionKind = transitionKind,
            UsedStageOverride = usedOverride,
            Reason = request.Reason?.Trim(),
            ActorUserId = callerUserId.Value,
            OccurredAtUtc = DateTime.UtcNow
        };

        opportunity.MoveStage(targetStage.Id, targetStage.StageKey, targetStage.LabelEn, targetStage.LabelAr, 1);
        _opportunityRepository.AddStageHistory(history);

        var receipt = new CrmIdempotencyReceipt
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId.Value,
            OperationKey = "crm.opportunities.stage",
            IdempotencyKeyHash = idempotencyKeyHash,
            PayloadHash = payloadHash,
            TargetEntityId = opportunity.Id,
            StatusCode = 200,
            ResponsePayloadJson = string.Empty,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(30)
        };

        _idempotencyStore.AddReceipt(receipt);

        await _unitOfWork.SaveChangesAsync(ct);

        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync("crm.opportunities", ct);
        return CrmOpportunityDtoMapper.MapToDto(opportunity, restrictedFields, _idEncryption, isReplay: false);
    }

    private static string ComputePayloadHash(MoveOpportunityStageCommand request)
    {
        var canonical = new
        {
            request.OpportunityId,
            request.TargetStageKey,
            Reason = request.Reason?.Trim()
        };
        var json = JsonSerializer.Serialize(canonical);
        return ComputeSha256(json);
    }

    private static string ComputeSha256(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
