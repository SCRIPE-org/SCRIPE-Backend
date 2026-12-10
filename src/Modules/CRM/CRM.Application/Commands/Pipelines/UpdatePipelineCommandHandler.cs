using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Common;
using CRM.Application.DTOs.Pipelines;
using CRM.Application.Queries.Pipelines;
using CRM.Domain.Constants;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Pipelines;

/// <summary>
/// Represents UpdatePipelineCommandHandler in the CRM module.
/// </summary>
public sealed class UpdatePipelineCommandHandler
    : IRequestHandler<UpdatePipelineCommand, Result<PipelineDefinitionDto>>
{
    private readonly ICrmPipelineRepository _pipelineRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public UpdatePipelineCommandHandler(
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
        UpdatePipelineCommand request,
        CancellationToken ct
    )
    {
        var tenantCheck = PipelineCommandResolutionHelper.EnsureManageAccess(_currentUser);
        if (tenantCheck.IsFailure)
            return tenantCheck.Error;
        var tenantId = tenantCheck.Value;

        var isNew = false;
        var pipeline = await PipelineCommandResolutionHelper.ResolvePipelineAsync(
            _pipelineRepository,
            _idEncryption,
            request.PipelineIdOrCode,
            ct
        );
        if (pipeline is null || pipeline.TenantId != tenantId)
        {
            isNew = true;
            var inferredEntity = !string.IsNullOrWhiteSpace(request.EntityType)
                ? (
                    string.Equals(request.EntityType, "lead", StringComparison.OrdinalIgnoreCase)
                        ? "lead"
                        : "deal"
                )
                : (
                    request.PipelineIdOrCode.Contains("lead", StringComparison.OrdinalIgnoreCase)
                        ? "lead"
                        : "deal"
                );
            pipeline = new CrmPipeline
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Key = PipelineCommandResolutionHelper.MapFrontendIdToCode(
                    request.PipelineIdOrCode.Trim()
                ),
                EntityType = inferredEntity,
                IsDefault = request.IsActive ?? false,
                NameEn = request.NameEn.Trim(),
                NameAr = request.NameAr?.Trim() ?? request.NameEn.Trim(),
                Version = 0,
            };
        }
        else
        {
            if (
                !string.IsNullOrWhiteSpace(request.ExpectedRowVersion)
                && !string.Equals(
                    request.ExpectedRowVersion.Trim(),
                    "auto",
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                var currentVersion =
                    pipeline.RowVersion != null
                        ? Convert.ToBase64String(pipeline.RowVersion)
                        : string.Empty;
                if (
                    !string.Equals(
                        request.ExpectedRowVersion.Trim(),
                        currentVersion,
                        StringComparison.Ordinal
                    )
                )
                {
                    return Error.Conflict(
                        "CRM_CONCURRENCY_CONFLICT",
                        "The pipeline was modified by another operation."
                    );
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(request.EntityType))
        {
            pipeline.EntityType = string.Equals(
                request.EntityType,
                "lead",
                StringComparison.OrdinalIgnoreCase
            )
                ? "lead"
                : "deal";
        }
        if (request.IsActive == true)
        {
            pipeline.IsDefault = true;
        }
        if (!string.IsNullOrWhiteSpace(request.AccessMode))
        {
            var requestedMode = string.Equals(
                request.AccessMode.Trim(),
                "Restricted",
                StringComparison.OrdinalIgnoreCase
            )
                ? CrmPipelineAccessMode.Restricted
                : CrmPipelineAccessMode.Standard;

            if (
                !isNew
                && pipeline.AccessMode == CrmPipelineAccessMode.Restricted
                && requestedMode == CrmPipelineAccessMode.Standard
                && !_currentUser.IsSystemProtectedAdmin
                && !_currentUser.HasPermission("crm.pipelines.restricted.override")
            )
            {
                return Error.Forbidden(
                    "CRM_FORBIDDEN",
                    "Downgrading a Restricted pipeline to Standard requires permission: crm.pipelines.restricted.override."
                );
            }

            pipeline.AccessMode = requestedMode;
        }
        pipeline.NameEn = request.NameEn.Trim();
        if (
            !string.IsNullOrWhiteSpace(request.NameAr)
            && request.NameAr.Trim() != request.NameEn.Trim()
        )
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
            UpdateDefaultPipelineCommandHandler.SynchronizeRelationalTransitions(
                pipeline,
                tenantId,
                request.TransitionsJson
            );
        }
        if (request.PropertiesJson is not null)
        {
            pipeline.PropertiesJson = request.PropertiesJson;
        }
        pipeline.Version += 1;
        pipeline.AdvanceRowVersion();

        var requestedKeys = request
            .Stages.Select(s => s.StageKey)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var toRemove = pipeline.Stages.Where(s => !requestedKeys.Contains(s.StageKey)).ToList();
        foreach (var rem in toRemove)
        {
            pipeline.Stages.Remove(rem);
        }

        var idx = 1;
        foreach (var inputStage in request.Stages.OrderBy(s => s.SortOrder))
        {
            var existing = pipeline.Stages.FirstOrDefault(s =>
                string.Equals(s.StageKey, inputStage.StageKey, StringComparison.OrdinalIgnoreCase)
            );
            if (existing is not null)
            {
                existing.SortOrder = idx++;
                existing.LabelEn = inputStage.LabelEn.Trim();
                if (
                    !string.IsNullOrWhiteSpace(inputStage.LabelAr)
                    && inputStage.LabelAr.Trim() != inputStage.LabelEn.Trim()
                )
                {
                    existing.LabelAr = inputStage.LabelAr.Trim();
                }
                else if (
                    string.IsNullOrWhiteSpace(existing.LabelAr)
                    || existing.LabelAr == existing.LabelEn
                )
                {
                    if (
                        CanonicalStageLocales.TryGetStageLabelAr(
                            inputStage.StageKey,
                            out var cStgAr
                        )
                    )
                        existing.LabelAr = cStgAr;
                }
                existing.ProbabilityPercent = inputStage.ProbabilityPercent;
                existing.RequiredExitFieldsJson = inputStage.RequiredExitFields is { Count: > 0 }
                    ? JsonSerializer.Serialize(inputStage.RequiredExitFields)
                    : null;
                if (!string.IsNullOrWhiteSpace(inputStage.StatusCategory))
                    existing.StatusCategory = inputStage.StatusCategory.Trim();
                if (inputStage.SlaTargetDays.HasValue)
                    existing.SlaTargetDays = inputStage.SlaTargetDays;
                if (inputStage.CanvasX.HasValue)
                    existing.CanvasX = inputStage.CanvasX;
                if (inputStage.CanvasY.HasValue)
                    existing.CanvasY = inputStage.CanvasY;
                if (inputStage.PropertiesJson is not null)
                    existing.PropertiesJson = inputStage.PropertiesJson;
                if (inputStage.TriggerDealConversion.HasValue)
                    existing.TriggerDealConversion = inputStage.TriggerDealConversion.Value;
                existing.AdvanceRowVersion();
            }
            else
            {
                var newLabelAr =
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
                        );

                pipeline.Stages.Add(
                    new CrmPipelineStage
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        PipelineId = pipeline.Id,
                        StageKey = inputStage.StageKey.Trim(),
                        SortOrder = idx++,
                        LabelEn = inputStage.LabelEn.Trim(),
                        LabelAr = newLabelAr,
                        ProbabilityPercent = inputStage.ProbabilityPercent,
                        RequiredExitFieldsJson = inputStage.RequiredExitFields is { Count: > 0 }
                            ? JsonSerializer.Serialize(inputStage.RequiredExitFields)
                            : null,
                        StatusCategory = inputStage.StatusCategory ?? "in_progress",
                        SlaTargetDays = inputStage.SlaTargetDays,
                        CanvasX = inputStage.CanvasX,
                        CanvasY = inputStage.CanvasY,
                        PropertiesJson = inputStage.PropertiesJson,
                        TriggerDealConversion = inputStage.TriggerDealConversion ?? false,
                    }
                );
            }
        }

        if (isNew)
        {
            await _pipelineRepository.AddAsync(pipeline, ct);
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result<PipelineDefinitionDto>.Success(
            GetAllPipelinesQueryHandler.MapPipeline(pipeline, _idEncryption)
        );
    }
}
