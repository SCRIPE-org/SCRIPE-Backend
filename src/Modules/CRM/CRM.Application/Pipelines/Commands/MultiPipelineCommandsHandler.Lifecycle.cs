using Core.Application.Common;
using CRM.Application.Pipelines.DTOs;
using CRM.Application.Pipelines.Queries;
using CRM.Domain.Entities;

namespace CRM.Application.Pipelines.Commands;

public sealed partial class MultiPipelineCommandsHandler
{
    public async Task<Result<PipelineDefinitionDto>> Handle(ActivatePipelineCommand request, CancellationToken ct)
    {
        var tenantCheck = EnsureManageAccess();
        if (tenantCheck.IsFailure) return tenantCheck.Error;

        var allPipelines = await _pipelineRepository.GetAllPipelinesAsync(ct);
        var target = await ResolvePipelineFromListAsync(allPipelines, request.PipelineIdOrCode);
        if (target is null)
        {
            return Error.NotFound("CRM_PIPELINE_NOT_FOUND", $"Pipeline '{request.PipelineIdOrCode}' was not found.");
        }

        foreach (var p in allPipelines.Where(p => string.Equals(p.EntityType, target.EntityType, StringComparison.OrdinalIgnoreCase)))
        {
            p.IsDefault = p.Id == target.Id;
            p.AdvanceRowVersion();
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result<PipelineDefinitionDto>.Success(GetAllPipelinesQueryHandler.MapPipeline(target, _idEncryption));
    }

    public async Task<Result<bool>> Handle(DeletePipelineCommand request, CancellationToken ct)
    {
        var tenantCheck = EnsureManageAccess();
        if (tenantCheck.IsFailure) return tenantCheck.Error;

        var target = await ResolvePipelineAsync(request.PipelineIdOrCode, ct);
        if (target is null)
        {
            return Error.NotFound("CRM_PIPELINE_NOT_FOUND", $"Pipeline '{request.PipelineIdOrCode}' was not found.");
        }

        if (target.IsDefault)
        {
            return Error.Validation("CRM_CANNOT_DELETE_ACTIVE_PIPELINE", "Cannot delete an active default pipeline. Activate another pipeline first.");
        }

        target.IsDeleted = true;
        target.DeletedAt = DateTime.UtcNow;
        await _unitOfWork.SaveChangesAsync(ct);
        return Result<bool>.Success(true);
    }

    public async Task<Result<PipelineDefinitionDto>> Handle(ReplacePipelineStageCommand request, CancellationToken ct)
    {
        var tenantCheck = EnsureManageAccess();
        if (tenantCheck.IsFailure) return tenantCheck.Error;

        var pipeline = await ResolvePipelineAsync(request.PipelineIdOrCode, ct);
        if (pipeline is null)
        {
            return Error.NotFound("CRM_PIPELINE_NOT_FOUND", $"Pipeline '{request.PipelineIdOrCode}' was not found.");
        }

        if (pipeline.Stages.Count <= 2)
        {
            return Error.Validation("CRM_PIPELINE_MIN_STAGES", "Cannot remove a stage when pipeline has 2 or fewer stages.");
        }

        if (string.Equals(request.StageKeyToRemove.Trim(), request.ReplacementStageKey.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return Error.Validation("CRM_STAGE_REPLACE_SAME_KEY", "Replacement stage key must be different from the stage being removed.");
        }

        var stageToRemove = pipeline.Stages.FirstOrDefault(s => string.Equals(s.StageKey, request.StageKeyToRemove.Trim(), StringComparison.OrdinalIgnoreCase));
        var replacementStage = pipeline.Stages.FirstOrDefault(s => string.Equals(s.StageKey, request.ReplacementStageKey.Trim(), StringComparison.OrdinalIgnoreCase));

        if (stageToRemove is null || replacementStage is null)
        {
            return Error.NotFound("CRM_STAGE_NOT_FOUND", "The specified stage or replacement stage was not found in this pipeline.");
        }

        await _pipelineRepository.ReplaceStageInRecordsAsync(pipeline.EntityType, stageToRemove.StageKey, replacementStage, ct);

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

        return Result<PipelineDefinitionDto>.Success(GetAllPipelinesQueryHandler.MapPipeline(pipeline, _idEncryption));
    }

    private Result<Guid> EnsureManageAccess()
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

        return Result<Guid>.Success(tenantId.Value);
    }

    private async Task<CrmPipeline?> ResolvePipelineAsync(string idOrCode, CancellationToken ct)
    {
        var trimmed = idOrCode.Trim();
        var decryptedId = _idEncryption.TryDecrypt(trimmed);
        if (decryptedId.HasValue && decryptedId.Value != Guid.Empty)
        {
            var byDecrypted = await _pipelineRepository.GetByIdWithStagesAsync(decryptedId.Value, ct);
            if (byDecrypted is not null) return byDecrypted;
        }
        if (Guid.TryParse(trimmed, out var rawGuid))
        {
            var byGuid = await _pipelineRepository.GetByIdWithStagesAsync(rawGuid, ct);
            if (byGuid is not null) return byGuid;
        }

        var mappedCode = MapFrontendIdToCode(trimmed);
        return await _pipelineRepository.GetByKeyWithStagesAsync(mappedCode, ct)
               ?? await _pipelineRepository.GetByKeyWithStagesAsync(trimmed, ct);
    }

    private Task<CrmPipeline?> ResolvePipelineFromListAsync(IReadOnlyList<CrmPipeline> list, string idOrCode)
    {
        var trimmed = idOrCode.Trim();
        var decryptedId = _idEncryption.TryDecrypt(trimmed);
        if (decryptedId.HasValue && decryptedId.Value != Guid.Empty)
        {
            var match = list.FirstOrDefault(p => p.Id == decryptedId.Value);
            if (match is not null) return Task.FromResult<CrmPipeline?>(match);
        }
        if (Guid.TryParse(trimmed, out var rawGuid))
        {
            var match = list.FirstOrDefault(p => p.Id == rawGuid);
            if (match is not null) return Task.FromResult<CrmPipeline?>(match);
        }

        var mappedCode = MapFrontendIdToCode(trimmed);
        var byCode = list.FirstOrDefault(p =>
            string.Equals(p.Key, mappedCode, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(p.Key, trimmed, StringComparison.OrdinalIgnoreCase));
        return Task.FromResult(byCode);
    }

    private static string MapFrontendIdToCode(string idOrCode) => idOrCode switch
    {
        "wf-deal-default" => "default",
        "wf-deal-fast-track" => "deal.fast_track",
        "wf-deal-sponsorship" => "deal.sports_sponsorship",
        "wf-deal-academy-enrollment" => "deal.academy_enrollment",
        "wf-deal-venue-booking" => "deal.venue_block_booking",
        "wf-lead-default" => "lead.default",
        "wf-lead-2stage-fast" => "lead.two_stage",
        "wf-lead-custom-3stage" => "lead.three_stage_deal",
        "wf-lead-standalone-manual" => "lead.standalone_manual",
        _ => idOrCode
    };
}
