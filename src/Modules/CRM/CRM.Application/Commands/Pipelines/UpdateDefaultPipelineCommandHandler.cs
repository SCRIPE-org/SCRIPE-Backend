using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Common;
using CRM.Application.DTOs.Pipelines;
using CRM.Domain.Constants;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Pipelines;

/// <summary>
/// Command handler updating tenant's default commercial pipeline definition and stages.
/// Supports unlimited transitions per stage (any-to-any, multiple forward/backward transitions per node, and port metadata in TransitionsJson).
/// </summary>
public sealed partial class UpdateDefaultPipelineCommandHandler
    : IRequestHandler<UpdateDefaultPipelineCommand, Result<PipelineDefinitionDto>>
{
    /// <summary>
    /// Operation key used for idempotency receipt persistence.
    /// </summary>
    public const string OperationKey = "crm.pipelines.update_default";

    private readonly ICrmPipelineRepository _pipelineRepository;
    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICrmIdempotencyStore? _idempotencyStore;

    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateDefaultPipelineCommandHandler"/> class.
    /// </summary>
    public UpdateDefaultPipelineCommandHandler(
        ICrmPipelineRepository pipelineRepository,
        ICrmOpportunityRepository opportunityRepository,
        ICRMUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICrmIdempotencyStore? idempotencyStore = null
    )
    {
        _pipelineRepository = pipelineRepository;
        _opportunityRepository = opportunityRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _idempotencyStore = idempotencyStore;
    }

    /// <summary>
    /// Validates and persists updates to the tenant's default commercial pipeline and stage configuration.
    /// </summary>
    public async Task<Result<PipelineDefinitionDto>> Handle(
        UpdateDefaultPipelineCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
        {
            return Error.Forbidden(
                "CRM_TENANT_CONTEXT_REQUIRED",
                "A valid tenant context is required."
            );
        }

        if (
            !_currentUser.IsSystemProtectedAdmin
            && !_currentUser.HasPermission("crm.pipelines.manage")
        )
        {
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "Missing required permission: crm.pipelines.manage."
            );
        }

        string keyHash = string.Empty;
        string payloadHash = string.Empty;
        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            var trimmedKey = request.IdempotencyKey.Trim();
            if (trimmedKey.Length > 255)
            {
                return Error.Validation(
                    "CRM_VALIDATION_FAILED",
                    "IdempotencyKey cannot exceed 255 characters."
                );
            }

            keyHash = CrmIdempotencyHelper.ComputeSha256(trimmedKey);
            payloadHash = ComputePayloadHash(request);

            if (_idempotencyStore is not null)
            {
                var existingReceipt = await _idempotencyStore.GetReceiptAsync(
                    tenantId.Value,
                    OperationKey,
                    keyHash,
                    ct
                );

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

        var pipeline =
            await _pipelineRepository.GetDefaultPipelineWithTrackingAsync(ct)
            ?? await _pipelineRepository.GetDefaultPipelineAsync(ct)
            ?? await _pipelineRepository.EnsureDefaultPipelineAsync(ct);

        if (
            !string.IsNullOrWhiteSpace(request.ExpectedRowVersion)
            && !string.Equals(
                request.ExpectedRowVersion.Trim(),
                "auto",
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            var expectedVersion = request.ExpectedRowVersion.Trim();
            var currentVersion =
                pipeline.RowVersion != null
                    ? Convert.ToBase64String(pipeline.RowVersion)
                    : string.Empty;
            if (!string.Equals(expectedVersion, currentVersion, StringComparison.Ordinal))
            {
                return Error.Conflict(
                    "CRM_CONCURRENCY_CONFLICT",
                    "The pipeline was modified by another operation."
                );
            }
        }

        var proposalItem =
            request.Stages.FirstOrDefault(s =>
                string.Equals(
                    s.StageKey,
                    DefaultStageKeys.Proposal,
                    StringComparison.OrdinalIgnoreCase
                )
            )
            ?? request.Stages.FirstOrDefault(s =>
                s.RequiredExitFields != null
                && s.RequiredExitFields.Any(f =>
                    string.Equals(f, "partyId", StringComparison.OrdinalIgnoreCase)
                )
            );
        var proposalNewSortOrder = proposalItem?.SortOrder ?? int.MaxValue;
        var newStageOrderMap = request.Stages.ToDictionary(
            s => s.StageKey,
            s => s.SortOrder,
            StringComparer.OrdinalIgnoreCase
        );

        if (proposalNewSortOrder < int.MaxValue)
        {
            var openUnlinkedOpportunities = await _opportunityRepository.GetOpenWithoutPartyAsync(
                ct
            );
            foreach (var opp in openUnlinkedOpportunities)
            {
                if (
                    newStageOrderMap.TryGetValue(opp.StageKey, out var newSortOrder)
                    && newSortOrder >= proposalNewSortOrder
                )
                {
                    return Error.Validation(
                        "CRM_OPPORTUNITY_PARTY_REQUIRED_ON_REORDER",
                        $"Cannot reorder pipeline: open opportunity '{opp.Title}' without a verified Customer Account or Contact would be moved to or after the Proposal stage."
                    );
                }
            }
        }

        pipeline.NameEn = request.NameEn.Trim();
        if (!string.IsNullOrWhiteSpace(request.NameAr) && request.NameAr.Trim() != request.NameEn.Trim())
        {
            pipeline.NameAr = request.NameAr.Trim();
        }
        else if (string.IsNullOrWhiteSpace(pipeline.NameAr) || pipeline.NameAr == pipeline.NameEn)
        {
            if (CanonicalStageLocales.TryGetPipelineNameAr(pipeline.Key, out var cPipeAr))
                pipeline.NameAr = cPipeAr;
        }
        if (request.TransitionsJson is not null)
        {
            pipeline.TransitionsJson = request.TransitionsJson;
        }
        pipeline.Version += 1;
        pipeline.AdvanceRowVersion();

        var sortOrdersChanged = pipeline.Stages.Any(stage =>
        {
            var inputStage = request.Stages.FirstOrDefault(s =>
                string.Equals(s.StageKey, stage.StageKey, StringComparison.OrdinalIgnoreCase)
            );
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

        var requestedKeys = request
            .Stages.Select(s => s.StageKey)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var stagesToRemove = pipeline
            .Stages.Where(s => !requestedKeys.Contains(s.StageKey))
            .ToList();
        foreach (var removed in stagesToRemove)
        {
            pipeline.Stages.Remove(removed);
        }

        foreach (var inputStage in request.Stages)
        {
            var existingStage = pipeline.Stages.FirstOrDefault(s =>
                string.Equals(s.StageKey, inputStage.StageKey, StringComparison.OrdinalIgnoreCase)
            );
            if (existingStage != null)
            {
                existingStage.SortOrder = inputStage.SortOrder;
                existingStage.LabelEn = inputStage.LabelEn.Trim();
                if (!string.IsNullOrWhiteSpace(inputStage.LabelAr) && inputStage.LabelAr.Trim() != inputStage.LabelEn.Trim())
                {
                    existingStage.LabelAr = inputStage.LabelAr.Trim();
                }
                else if (string.IsNullOrWhiteSpace(existingStage.LabelAr) || existingStage.LabelAr == existingStage.LabelEn)
                {
                    if (CanonicalStageLocales.TryGetStageLabelAr(inputStage.StageKey, out var cStgAr))
                        existingStage.LabelAr = cStgAr;
                }
                existingStage.ProbabilityPercent = inputStage.ProbabilityPercent;
                existingStage.RequiredExitFieldsJson =
                    inputStage.RequiredExitFields != null && inputStage.RequiredExitFields.Count > 0
                        ? JsonSerializer.Serialize(inputStage.RequiredExitFields)
                        : null;
                if (!string.IsNullOrWhiteSpace(inputStage.StatusCategory))
                {
                    existingStage.StatusCategory = inputStage.StatusCategory.Trim();
                }
                if (inputStage.SlaTargetDays.HasValue)
                {
                    existingStage.SlaTargetDays = inputStage.SlaTargetDays.Value;
                }
                if (inputStage.CanvasX.HasValue)
                {
                    existingStage.CanvasX = inputStage.CanvasX.Value;
                }
                if (inputStage.CanvasY.HasValue)
                {
                    existingStage.CanvasY = inputStage.CanvasY.Value;
                }
                if (inputStage.PropertiesJson is not null)
                {
                    existingStage.PropertiesJson = inputStage.PropertiesJson;
                }
                if (inputStage.TriggerDealConversion.HasValue)
                {
                    existingStage.TriggerDealConversion = inputStage.TriggerDealConversion.Value;
                }
                existingStage.AdvanceRowVersion();
            }
            else
            {
                var newStage = new CrmPipelineStage
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId.Value,
                    PipelineId = pipeline.Id,
                    StageKey = inputStage.StageKey.Trim(),
                    SortOrder = inputStage.SortOrder,
                    LabelEn = inputStage.LabelEn.Trim(),
                    LabelAr = (!string.IsNullOrWhiteSpace(inputStage.LabelAr) && inputStage.LabelAr.Trim() != inputStage.LabelEn.Trim())
                        ? inputStage.LabelAr.Trim()
                        : (CanonicalStageLocales.TryGetStageLabelAr(inputStage.StageKey, out var cNewAr) ? cNewAr : inputStage.LabelAr?.Trim()),
                    ProbabilityPercent = inputStage.ProbabilityPercent,
                    RequiredExitFieldsJson =
                        inputStage.RequiredExitFields != null
                        && inputStage.RequiredExitFields.Count > 0
                            ? JsonSerializer.Serialize(inputStage.RequiredExitFields)
                            : null,
                    StatusCategory = !string.IsNullOrWhiteSpace(inputStage.StatusCategory)
                        ? inputStage.StatusCategory.Trim()
                        : "in_progress",
                    SlaTargetDays = inputStage.SlaTargetDays,
                    CanvasX = inputStage.CanvasX,
                    CanvasY = inputStage.CanvasY,
                    PropertiesJson = inputStage.PropertiesJson,
                    TriggerDealConversion = inputStage.TriggerDealConversion ?? false,
                };
                pipeline.Stages.Add(newStage);
            }
        }

        if (request.TransitionsJson is not null)
        {
            SynchronizeRelationalTransitions(pipeline, tenantId.Value, request.TransitionsJson);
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
                ReplayCount = 0,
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
            ct
        );

        if (raceOutcome.HasValue)
        {
            return raceOutcome.Value;
        }

        return Result<PipelineDefinitionDto>.Success(dto);
    }
}
