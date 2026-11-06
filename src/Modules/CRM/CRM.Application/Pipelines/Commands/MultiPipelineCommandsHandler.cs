using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Pipelines.DTOs;
using CRM.Application.Pipelines.Queries;
using CRM.Domain.Entities;
using CRM.Domain.Interfaces;

namespace CRM.Application.Pipelines.Commands;

public sealed partial class MultiPipelineCommandsHandler :
    IRequestHandler<CreatePipelineCommand, Result<PipelineDefinitionDto>>,
    IRequestHandler<UpdatePipelineCommand, Result<PipelineDefinitionDto>>,
    IRequestHandler<ActivatePipelineCommand, Result<PipelineDefinitionDto>>,
    IRequestHandler<DeletePipelineCommand, Result<bool>>,
    IRequestHandler<ReplacePipelineStageCommand, Result<PipelineDefinitionDto>>
{
    private readonly ICrmPipelineRepository _pipelineRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public MultiPipelineCommandsHandler(
        ICrmPipelineRepository pipelineRepository,
        ICRMUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption)
    {
        _pipelineRepository = pipelineRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result<PipelineDefinitionDto>> Handle(CreatePipelineCommand request, CancellationToken ct)
    {
        var tenantCheck = EnsureManageAccess();
        if (tenantCheck.IsFailure) return tenantCheck.Error;
        var tenantId = tenantCheck.Value;

        var entityType = string.Equals(request.EntityType, "lead", StringComparison.OrdinalIgnoreCase) ? "lead" : "deal";
        var code = !string.IsNullOrWhiteSpace(request.Code)
            ? request.Code.Trim()
            : $"{entityType}.custom_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";

        CrmPipeline? template = null;
        if (!string.IsNullOrWhiteSpace(request.CloneFromIdOrCode))
        {
            template = await ResolvePipelineAsync(request.CloneFromIdOrCode, ct);
        }

        var pipelineId = Guid.NewGuid();
        var pipeline = new CrmPipeline
        {
            Id = pipelineId,
            TenantId = tenantId,
            Key = code,
            EntityType = template?.EntityType ?? entityType,
            IsDefault = false,
            NameEn = request.NameEn.Trim(),
            NameAr = request.NameAr?.Trim() ?? request.NameEn.Trim(),
            PropertiesJson = request.PropertiesJson ?? template?.PropertiesJson,
            TransitionsJson = request.TransitionsJson ?? template?.TransitionsJson,
            Version = 1
        };

        if (request.Stages is { Count: >= 2 })
        {
            foreach (var s in request.Stages.OrderBy(x => x.SortOrder))
            {
                pipeline.Stages.Add(new CrmPipelineStage
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PipelineId = pipelineId,
                    StageKey = s.StageKey.Trim(),
                    SortOrder = s.SortOrder,
                    LabelEn = s.LabelEn.Trim(),
                    LabelAr = s.LabelAr?.Trim(),
                    ProbabilityPercent = s.ProbabilityPercent,
                    RequiredExitFieldsJson = s.RequiredExitFields is { Count: > 0 } ? JsonSerializer.Serialize(s.RequiredExitFields) : null,
                    StatusCategory = s.StatusCategory ?? "in_progress",
                    SlaTargetDays = s.SlaTargetDays,
                    CanvasX = s.CanvasX,
                    CanvasY = s.CanvasY,
                    PropertiesJson = s.PropertiesJson,
                    TriggerDealConversion = s.TriggerDealConversion ?? false
                });
            }
        }
        else if (template is not null && template.Stages.Count >= 2)
        {
            foreach (var s in template.Stages.OrderBy(x => x.SortOrder))
            {
                pipeline.Stages.Add(new CrmPipelineStage
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PipelineId = pipelineId,
                    StageKey = s.StageKey,
                    SortOrder = s.SortOrder,
                    LabelEn = s.LabelEn,
                    LabelAr = s.LabelAr,
                    ProbabilityPercent = s.ProbabilityPercent,
                    RequiredExitFieldsJson = s.RequiredExitFieldsJson,
                    StatusCategory = s.StatusCategory,
                    SlaTargetDays = s.SlaTargetDays,
                    CanvasX = s.CanvasX,
                    CanvasY = s.CanvasY,
                    PropertiesJson = s.PropertiesJson,
                    TriggerDealConversion = s.TriggerDealConversion
                });
            }
        }
        else
        {
            pipeline.Stages.Add(new CrmPipelineStage
            {
                Id = Guid.NewGuid(), TenantId = tenantId, PipelineId = pipelineId,
                StageKey = entityType == "lead" ? "lead.new" : "default.discovery",
                SortOrder = 1, LabelEn = entityType == "lead" ? "New" : "Discovery", LabelAr = entityType == "lead" ? "جديد" : "استكشاف",
                ProbabilityPercent = 20, StatusCategory = "todo"
            });
            pipeline.Stages.Add(new CrmPipelineStage
            {
                Id = Guid.NewGuid(), TenantId = tenantId, PipelineId = pipelineId,
                StageKey = entityType == "lead" ? "lead.converted" : "default.proposal",
                SortOrder = 2, LabelEn = entityType == "lead" ? "Converted" : "Proposal & Closing", LabelAr = entityType == "lead" ? "تم التحويل" : "العرض والإغلاق",
                ProbabilityPercent = entityType == "lead" ? 100 : 80, StatusCategory = entityType == "lead" ? "done" : "in_progress",
                TriggerDealConversion = entityType == "lead"
            });
        }

        if (!string.IsNullOrWhiteSpace(pipeline.TransitionsJson))
        {
            UpdateDefaultPipelineCommandHandler.SynchronizeRelationalTransitions(pipeline, tenantId, pipeline.TransitionsJson);
        }

        await _pipelineRepository.AddAsync(pipeline, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result<PipelineDefinitionDto>.Success(GetAllPipelinesQueryHandler.MapPipeline(pipeline, _idEncryption));
    }

    public async Task<Result<PipelineDefinitionDto>> Handle(UpdatePipelineCommand request, CancellationToken ct)
    {
        var tenantCheck = EnsureManageAccess();
        if (tenantCheck.IsFailure) return tenantCheck.Error;
        var tenantId = tenantCheck.Value;

        var isNew = false;
        var pipeline = await ResolvePipelineAsync(request.PipelineIdOrCode, ct);
        if (pipeline is null)
        {
            isNew = true;
            var inferredEntity = !string.IsNullOrWhiteSpace(request.EntityType)
                ? (string.Equals(request.EntityType, "lead", StringComparison.OrdinalIgnoreCase) ? "lead" : "deal")
                : (request.PipelineIdOrCode.Contains("lead", StringComparison.OrdinalIgnoreCase) ? "lead" : "deal");
            pipeline = new CrmPipeline
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Key = MapFrontendIdToCode(request.PipelineIdOrCode.Trim()),
                EntityType = inferredEntity,
                IsDefault = request.IsActive ?? false,
                NameEn = request.NameEn.Trim(),
                NameAr = request.NameAr?.Trim() ?? request.NameEn.Trim(),
                Version = 0
            };
        }

        if (!string.IsNullOrWhiteSpace(request.EntityType))
        {
            pipeline.EntityType = string.Equals(request.EntityType, "lead", StringComparison.OrdinalIgnoreCase) ? "lead" : "deal";
        }
        if (request.IsActive == true)
        {
            pipeline.IsDefault = true;
        }
        pipeline.NameEn = request.NameEn.Trim();
        pipeline.NameAr = request.NameAr?.Trim();
        if (request.TransitionsJson is not null)
        {
            pipeline.TransitionsJson = request.TransitionsJson;
            UpdateDefaultPipelineCommandHandler.SynchronizeRelationalTransitions(pipeline, tenantId, request.TransitionsJson);
        }
        if (request.PropertiesJson is not null)
        {
            pipeline.PropertiesJson = request.PropertiesJson;
        }
        pipeline.Version += 1;
        pipeline.AdvanceRowVersion();

        var requestedKeys = request.Stages.Select(s => s.StageKey).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var toRemove = pipeline.Stages.Where(s => !requestedKeys.Contains(s.StageKey)).ToList();
        foreach (var rem in toRemove)
        {
            pipeline.Stages.Remove(rem);
        }

        var idx = 1;
        foreach (var inputStage in request.Stages.OrderBy(s => s.SortOrder))
        {
            var existing = pipeline.Stages.FirstOrDefault(s => string.Equals(s.StageKey, inputStage.StageKey, StringComparison.OrdinalIgnoreCase));
            if (existing is not null)
            {
                existing.SortOrder = idx++;
                existing.LabelEn = inputStage.LabelEn.Trim();
                existing.LabelAr = inputStage.LabelAr?.Trim();
                existing.ProbabilityPercent = inputStage.ProbabilityPercent;
                existing.RequiredExitFieldsJson = inputStage.RequiredExitFields is { Count: > 0 }
                    ? JsonSerializer.Serialize(inputStage.RequiredExitFields)
                    : null;
                if (!string.IsNullOrWhiteSpace(inputStage.StatusCategory)) existing.StatusCategory = inputStage.StatusCategory.Trim();
                if (inputStage.SlaTargetDays.HasValue) existing.SlaTargetDays = inputStage.SlaTargetDays;
                if (inputStage.CanvasX.HasValue) existing.CanvasX = inputStage.CanvasX;
                if (inputStage.CanvasY.HasValue) existing.CanvasY = inputStage.CanvasY;
                if (inputStage.PropertiesJson is not null) existing.PropertiesJson = inputStage.PropertiesJson;
                if (inputStage.TriggerDealConversion.HasValue) existing.TriggerDealConversion = inputStage.TriggerDealConversion.Value;
                existing.AdvanceRowVersion();
            }
            else
            {
                pipeline.Stages.Add(new CrmPipelineStage
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PipelineId = pipeline.Id,
                    StageKey = inputStage.StageKey.Trim(),
                    SortOrder = idx++,
                    LabelEn = inputStage.LabelEn.Trim(),
                    LabelAr = inputStage.LabelAr?.Trim(),
                    ProbabilityPercent = inputStage.ProbabilityPercent,
                    RequiredExitFieldsJson = inputStage.RequiredExitFields is { Count: > 0 }
                        ? JsonSerializer.Serialize(inputStage.RequiredExitFields)
                        : null,
                    StatusCategory = inputStage.StatusCategory ?? "in_progress",
                    SlaTargetDays = inputStage.SlaTargetDays,
                    CanvasX = inputStage.CanvasX,
                    CanvasY = inputStage.CanvasY,
                    PropertiesJson = inputStage.PropertiesJson,
                    TriggerDealConversion = inputStage.TriggerDealConversion ?? false
                });
            }
        }

        if (isNew)
        {
            await _pipelineRepository.AddAsync(pipeline, ct);
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result<PipelineDefinitionDto>.Success(GetAllPipelinesQueryHandler.MapPipeline(pipeline, _idEncryption));
    }
}
