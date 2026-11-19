using System.Text.Json;
using CRM.Application.Common;
using CRM.Domain.Constants;
using CRM.Domain.Entities;

namespace CRM.Application.Commands.Pipelines;

/// <summary>
/// Pipeline stage reconciliation and transition synchronization for <see cref="UpdateDefaultPipelineCommandHandler"/>.
/// </summary>
public sealed partial class UpdateDefaultPipelineCommandHandler
{
    private async Task ReconcilePipelineStagesAsync(
        CrmPipeline pipeline,
        UpdateDefaultPipelineCommand request,
        Guid tenantId,
        CancellationToken ct
    )
    {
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
                if (
                    !string.IsNullOrWhiteSpace(inputStage.LabelAr)
                    && inputStage.LabelAr.Trim() != inputStage.LabelEn.Trim()
                )
                {
                    existingStage.LabelAr = inputStage.LabelAr.Trim();
                }
                else if (
                    string.IsNullOrWhiteSpace(existingStage.LabelAr)
                    || existingStage.LabelAr == existingStage.LabelEn
                )
                {
                    if (
                        CanonicalStageLocales.TryGetStageLabelAr(
                            inputStage.StageKey,
                            out var cStgAr
                        )
                    )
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
                    TenantId = tenantId,
                    PipelineId = pipeline.Id,
                    StageKey = inputStage.StageKey.Trim(),
                    SortOrder = inputStage.SortOrder,
                    LabelEn = inputStage.LabelEn.Trim(),
                    LabelAr =
                        (
                            !string.IsNullOrWhiteSpace(inputStage.LabelAr)
                            && inputStage.LabelAr.Trim() != inputStage.LabelEn.Trim()
                        )
                            ? inputStage.LabelAr.Trim()
                            : (
                                CanonicalStageLocales.TryGetStageLabelAr(
                                    inputStage.StageKey,
                                    out var cNewAr
                                )
                                    ? cNewAr
                                    : inputStage.LabelAr?.Trim()
                            ),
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
            SynchronizeRelationalTransitions(pipeline, tenantId, request.TransitionsJson);
        }
    }
}
