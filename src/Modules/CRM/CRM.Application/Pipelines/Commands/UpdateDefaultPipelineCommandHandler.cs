using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Common;
using CRM.Application.Pipelines.DTOs;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Pipelines.Commands;

/// <summary>
/// Command handler updating tenant's default commercial pipeline definition and stages.
/// Enforces:
/// 1. PBAC permission 'crm.pipelines.manage'.
/// 2. Optimistic concurrency control via ExpectedRowVersion.
/// 3. Reorder Party Protection: open unlinked deals must not be moved to/after Proposal.
/// 4. Pipeline.Version incrementation and RowVersion advancement.
/// 5. Immutable history preservation (never updates prior stage history snapshots).
/// 6. Durable idempotency receipt persistence and replay.
/// </summary>
public sealed class UpdateDefaultPipelineCommandHandler : IRequestHandler<UpdateDefaultPipelineCommand, Result<PipelineDefinitionDto>>
{
    public const string OperationKey = "crm.pipelines.update_default";

    private readonly ICrmPipelineRepository _pipelineRepository;
    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICrmIdempotencyStore? _idempotencyStore;

    public UpdateDefaultPipelineCommandHandler(
        ICrmPipelineRepository pipelineRepository,
        ICrmOpportunityRepository opportunityRepository,
        ICRMUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICrmIdempotencyStore? idempotencyStore = null)
    {
        _pipelineRepository = pipelineRepository;
        _opportunityRepository = opportunityRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _idempotencyStore = idempotencyStore;
    }

    public async Task<Result<PipelineDefinitionDto>> Handle(UpdateDefaultPipelineCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Forbidden("CRM_TENANT_CONTEXT_REQUIRED", "A valid tenant context is required.");
        }

        if (!_currentUser.IsSystemProtectedAdmin && !_currentUser.HasPermission("crm.pipelines.manage"))
        {
            return Error.Forbidden("CRM_FORBIDDEN", "Missing required permission: crm.pipelines.manage.");
        }

        string keyHash = string.Empty;
        string payloadHash = string.Empty;
        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            var trimmedKey = request.IdempotencyKey.Trim();
            if (trimmedKey.Length > 255)
            {
                return Error.Validation("CRM_VALIDATION_FAILED", "IdempotencyKey cannot exceed 255 characters.");
            }

            keyHash = CrmIdempotencyHelper.ComputeSha256(trimmedKey);
            payloadHash = ComputePayloadHash(request);

            if (_idempotencyStore is not null)
            {
                var existingReceipt = await _idempotencyStore.GetReceiptAsync(
                    tenantId.Value,
                    OperationKey,
                    keyHash,
                    ct);

                if (existingReceipt is not null)
                {
                    if (!CrmIdempotencyHelper.HashesMatch(existingReceipt.PayloadHash, payloadHash))
                    {
                        return CrmIdempotencyHelper.PayloadMismatchError();
                    }

                    return await RehydrateReplayResponseAsync(existingReceipt, ct);
                }
            }
        }

        var pipeline = await _pipelineRepository.GetDefaultPipelineAsync(ct)
                       ?? await _pipelineRepository.EnsureDefaultPipelineAsync(ct);

        // Optimistic concurrency check
        if (!string.IsNullOrWhiteSpace(request.ExpectedRowVersion))
        {
            var expectedVersion = request.ExpectedRowVersion.Trim();
            var currentVersion = pipeline.RowVersion != null ? Convert.ToBase64String(pipeline.RowVersion) : string.Empty;
            if (!string.Equals(expectedVersion, currentVersion, StringComparison.Ordinal))
            {
                return Error.Conflict("CRM_CONCURRENCY_CONFLICT", "The pipeline was modified by another operation.");
            }
        }

        // Reorder Party Protection (C1-B2):
        // If any Open, !IsDeleted Opportunity in the tenant has PartyId == null and currently sits on a stage
        // whose updated SortOrder would be >= proposalStage.SortOrder, the reorder is rejected with
        // 422 CRM_OPPORTUNITY_PARTY_REQUIRED_ON_REORDER
        var proposalItem = request.Stages.First(s => string.Equals(s.StageKey, DefaultStageKeys.Proposal, StringComparison.OrdinalIgnoreCase));
        var proposalNewSortOrder = proposalItem.SortOrder;
        var newStageOrderMap = request.Stages.ToDictionary(s => s.StageKey, s => s.SortOrder, StringComparer.OrdinalIgnoreCase);

        var openUnlinkedOpportunities = await _opportunityRepository.GetOpenWithoutPartyAsync(ct);
        foreach (var opp in openUnlinkedOpportunities)
        {
            if (newStageOrderMap.TryGetValue(opp.StageKey, out var newSortOrder))
            {
                if (newSortOrder >= proposalNewSortOrder)
                {
                    return Error.Validation(
                        "CRM_OPPORTUNITY_PARTY_REQUIRED_ON_REORDER",
                        $"Cannot reorder pipeline: open opportunity '{opp.Title}' without a verified party would be moved to or after the Proposal stage."
                    );
                }
            }
        }

        // Apply pipeline updates
        pipeline.NameEn = request.NameEn.Trim();
        pipeline.NameAr = request.NameAr?.Trim();
        pipeline.Version += 1;
        pipeline.AdvanceRowVersion();

        // Two-phase update to prevent PostgreSQL unique constraint violations (23505 / UQ_stages_pipeline_sort_order)
        // when swapping stage sort orders in-place:
        var sortOrdersChanged = pipeline.Stages.Any(stage =>
        {
            var inputStage = request.Stages.FirstOrDefault(s => string.Equals(s.StageKey, stage.StageKey, StringComparison.OrdinalIgnoreCase));
            return inputStage != null && stage.SortOrder != inputStage.SortOrder;
        });

        if (sortOrdersChanged)
        {
            var tempSortOrder = -1000;
            foreach (var stage in pipeline.Stages)
            {
                stage.SortOrder = tempSortOrder--;
            }
            await _unitOfWork.SaveChangesAsync(ct);
        }

        // Update each stage in pipeline with target positive sort order and properties
        foreach (var stage in pipeline.Stages)
        {
            var inputStage = request.Stages.FirstOrDefault(s => string.Equals(s.StageKey, stage.StageKey, StringComparison.OrdinalIgnoreCase));
            if (inputStage != null)
            {
                stage.SortOrder = inputStage.SortOrder;
                stage.LabelEn = inputStage.LabelEn.Trim();
                stage.LabelAr = inputStage.LabelAr?.Trim();
                stage.ProbabilityPercent = inputStage.ProbabilityPercent;
                stage.RequiredExitFieldsJson = inputStage.RequiredExitFields != null && inputStage.RequiredExitFields.Count > 0
                    ? JsonSerializer.Serialize(inputStage.RequiredExitFields)
                    : null;
                stage.AdvanceRowVersion();
            }
        }

        var dto = MapPipelineToDto(pipeline, proposalNewSortOrder);

        if (!string.IsNullOrEmpty(keyHash) && _idempotencyStore is not null)
        {
            var receipt = new CrmIdempotencyReceipt
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                OperationKey = OperationKey,
                IdempotencyKeyHash = keyHash,
                PayloadHash = payloadHash,
                TargetEntityId = pipeline.Id,
                StatusCode = 200,
                ResponsePayloadJson = CrmIdempotencyHelper.SerializeSnapshot(dto),
                ExpiresAtUtc = DateTime.UtcNow.AddHours(24),
                ReplayCount = 0
            };
            _idempotencyStore.AddReceipt(receipt);
        }

        var raceOutcome = await CrmIdempotencyHelper.SaveWithRaceRecoveryAsync(
            _unitOfWork,
            _idempotencyStore,
            tenantId.Value,
            OperationKey,
            keyHash,
            payloadHash,
            winningReceipt => RehydrateReplayResponseAsync(winningReceipt, ct),
            ct);

        if (raceOutcome.HasValue)
        {
            return raceOutcome.Value;
        }

        return Result<PipelineDefinitionDto>.Success(dto);
    }

    private PipelineDefinitionDto MapPipelineToDto(CrmPipeline pipeline, int proposalSortOrder)
    {
        var stages = pipeline.Stages.OrderBy(s => s.SortOrder).ToList();
        var stageDtos = stages.Select(s =>
        {
            var requiredExitFields = new List<string>();
            if (!string.IsNullOrWhiteSpace(s.RequiredExitFieldsJson))
            {
                try
                {
                    requiredExitFields = JsonSerializer.Deserialize<List<string>>(s.RequiredExitFieldsJson) ?? new List<string>();
                }
                catch
                {
                    requiredExitFields = new List<string>();
                }
            }

            var stageRowVersion = s.RowVersion != null ? Convert.ToBase64String(s.RowVersion) : string.Empty;
            return new PipelineStageConfigDto(
                StageId: _idEncryption.Encrypt(s.Id),
                StageKey: s.StageKey,
                SortOrder: s.SortOrder,
                LabelEn: s.LabelEn,
                LabelAr: s.LabelAr,
                ProbabilityPercent: s.ProbabilityPercent,
                RequiredExitFields: requiredExitFields,
                RequiresVerifiedParty: s.RequiresVerifiedParty(proposalSortOrder),
                RowVersion: stageRowVersion
            );
        }).ToList();

        var pipelineRowVersion = pipeline.RowVersion != null ? Convert.ToBase64String(pipeline.RowVersion) : string.Empty;

        return new PipelineDefinitionDto(
            PipelineId: _idEncryption.Encrypt(pipeline.Id),
            Code: pipeline.Key,
            NameEn: pipeline.NameEn,
            NameAr: pipeline.NameAr,
            Version: pipeline.Version,
            RowVersion: pipelineRowVersion,
            Stages: stageDtos
        );
    }

    private async Task<Result<PipelineDefinitionDto>> RehydrateReplayResponseAsync(
        CrmIdempotencyReceipt receipt,
        CancellationToken ct)
    {
        if (_idempotencyStore is not null)
        {
            await _idempotencyStore.UpdateReplayAsync(receipt.Id, DateTime.UtcNow, ct);
        }

        var cachedDto = CrmIdempotencyHelper.TryDeserializeSnapshot<PipelineDefinitionDto>(receipt.ResponsePayloadJson);
        if (cachedDto is not null)
        {
            return Result.Replay(cachedDto);
        }

        var existingPipeline = await _pipelineRepository.GetDefaultPipelineAsync(ct);
        if (existingPipeline is not null)
        {
            var proposalStage = existingPipeline.Stages.FirstOrDefault(s =>
                string.Equals(s.StageKey, DefaultStageKeys.Proposal, StringComparison.OrdinalIgnoreCase));
            return Result.Replay(MapPipelineToDto(existingPipeline, proposalStage?.SortOrder ?? 4));
        }

        return Error.NotFound("CRM_PIPELINE_NOT_FOUND", "Default pipeline was not found.");
    }

    private static string ComputePayloadHash(UpdateDefaultPipelineCommand request)
    {
        var stagesSignature = request.Stages is null
            ? string.Empty
            : string.Join(
                ";",
                request.Stages
                    .OrderBy(s => s.StageKey, StringComparer.OrdinalIgnoreCase)
                    .Select(s => string.Join(
                        ":",
                        s.StageKey?.Trim().ToLowerInvariant() ?? string.Empty,
                        s.SortOrder.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        s.LabelEn?.Trim() ?? string.Empty,
                        s.LabelAr?.Trim() ?? string.Empty,
                        s.ProbabilityPercent?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty,
                        s.RequiredExitFields is null ? string.Empty : string.Join(",", s.RequiredExitFields.OrderBy(f => f, StringComparer.OrdinalIgnoreCase)))));

        var raw = string.Join(
            "|",
            request.NameEn?.Trim() ?? string.Empty,
            request.NameAr?.Trim() ?? string.Empty,
            stagesSignature);

        return CrmIdempotencyHelper.ComputeSha256(raw);
    }
}
