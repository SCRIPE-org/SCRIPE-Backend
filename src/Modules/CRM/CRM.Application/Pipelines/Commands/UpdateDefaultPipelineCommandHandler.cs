using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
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
/// </summary>
public sealed class UpdateDefaultPipelineCommandHandler : IRequestHandler<UpdateDefaultPipelineCommand, Result<PipelineDefinitionDto>>
{
    private readonly ICrmPipelineRepository _pipelineRepository;
    private readonly ICrmOpportunityRepository _opportunityRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public UpdateDefaultPipelineCommandHandler(
        ICrmPipelineRepository pipelineRepository,
        ICrmOpportunityRepository opportunityRepository,
        ICRMUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption)
    {
        _pipelineRepository = pipelineRepository;
        _opportunityRepository = opportunityRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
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

        await _unitOfWork.SaveChangesAsync(ct);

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
                RequiresVerifiedParty: s.RequiresVerifiedParty(proposalNewSortOrder),
                RowVersion: stageRowVersion
            );
        }).ToList();

        var pipelineRowVersion = pipeline.RowVersion != null ? Convert.ToBase64String(pipeline.RowVersion) : string.Empty;

        var dto = new PipelineDefinitionDto(
            PipelineId: _idEncryption.Encrypt(pipeline.Id),
            Code: pipeline.Key,
            NameEn: pipeline.NameEn,
            NameAr: pipeline.NameAr,
            Version: pipeline.Version,
            RowVersion: pipelineRowVersion,
            Stages: stageDtos
        );

        return Result<PipelineDefinitionDto>.Success(dto);
    }
}
