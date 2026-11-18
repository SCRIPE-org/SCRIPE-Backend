using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Common;
using CRM.Application.DTOs.Pipelines;
using CRM.Application.Queries.Pipelines;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Pipelines;

/// <summary>
/// Represents ReplacePipelineStageCommandHandler in the CRM module.
/// </summary>
public sealed class ReplacePipelineStageCommandHandler
    : IRequestHandler<ReplacePipelineStageCommand, Result<PipelineDefinitionDto>>
{
    private readonly ICrmPipelineRepository _pipelineRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public ReplacePipelineStageCommandHandler(
        ICrmPipelineRepository pipelineRepository,
        ICRMUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _pipelineRepository = pipelineRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result<PipelineDefinitionDto>> Handle(
        ReplacePipelineStageCommand request,
        CancellationToken ct
    )
    {
        var tenantCheck = PipelineCommandResolutionHelper.EnsureManageAccess(_currentUser);
        if (tenantCheck.IsFailure)
            return tenantCheck.Error;

        var tenantId = _currentUser.EffectiveTenantId!.Value;
        var pipeline = await PipelineCommandResolutionHelper.ResolvePipelineAsync(
            _pipelineRepository,
            _idEncryption,
            request.PipelineIdOrCode,
            ct
        );
        if (pipeline is null || pipeline.IsDeleted || pipeline.TenantId != tenantId)
        {
            return Error.NotFound(
                "CRM_PIPELINE_NOT_FOUND",
                $"Pipeline '{request.PipelineIdOrCode}' was not found."
            );
        }

        if (pipeline.Stages.Count <= 2)
        {
            return Error.Validation(
                "CRM_PIPELINE_MIN_STAGES",
                "Cannot remove a stage when pipeline has 2 or fewer stages."
            );
        }

        if (
            string.Equals(
                request.StageKeyToRemove.Trim(),
                request.ReplacementStageKey.Trim(),
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return Error.Validation(
                "CRM_STAGE_REPLACE_SAME_KEY",
                "Replacement stage key must be different from the stage being removed."
            );
        }

        var stageToRemove = pipeline.Stages.FirstOrDefault(s =>
            string.Equals(
                s.StageKey,
                request.StageKeyToRemove.Trim(),
                StringComparison.OrdinalIgnoreCase
            )
        );
        var replacementStage = pipeline.Stages.FirstOrDefault(s =>
            string.Equals(
                s.StageKey,
                request.ReplacementStageKey.Trim(),
                StringComparison.OrdinalIgnoreCase
            )
        );

        if (stageToRemove is null || replacementStage is null)
        {
            return Error.NotFound(
                "CRM_STAGE_NOT_FOUND",
                "The specified stage or replacement stage was not found in this pipeline."
            );
        }

        await _pipelineRepository.ReplaceStageInRecordsAsync(
            pipeline.EntityType,
            stageToRemove.StageKey,
            replacementStage,
            ct
        );

        pipeline.Stages.Remove(stageToRemove);
        var orderedRemaining = pipeline.Stages.OrderBy(s => s.SortOrder).ToList();
        for (var i = 0; i < orderedRemaining.Count; i++)
        {
            orderedRemaining[i].SortOrder = i + 1;
            orderedRemaining[i].AdvanceRowVersion();
        }

        pipeline.Version += 1;
        pipeline.AdvanceRowVersion();
        await _unitOfWork.SaveChangesAsync(ct);

        return Result<PipelineDefinitionDto>.Success(
            GetAllPipelinesQueryHandler.MapPipeline(pipeline, _idEncryption)
        );
    }
}
