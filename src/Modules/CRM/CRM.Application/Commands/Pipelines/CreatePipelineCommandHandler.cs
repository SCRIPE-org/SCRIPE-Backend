using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.Common;
using CRM.Application.DTOs.Pipelines;
using CRM.Application.Queries.Pipelines;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Commands.Pipelines;

/// <summary>
/// Represents CreatePipelineCommandHandler in the CRM module.
/// </summary>
public sealed class CreatePipelineCommandHandler
    : IRequestHandler<CreatePipelineCommand, Result<PipelineDefinitionDto>>
{
    private readonly ICrmPipelineRepository _pipelineRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public CreatePipelineCommandHandler(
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
        CreatePipelineCommand request,
        CancellationToken ct
    )
    {
        var tenantCheck = PipelineCommandResolutionHelper.EnsureManageAccess(_currentUser);
        if (tenantCheck.IsFailure)
            return tenantCheck.Error;
        var tenantId = tenantCheck.Value;

        var entityType = string.Equals(
            request.EntityType,
            "lead",
            StringComparison.OrdinalIgnoreCase
        )
            ? "lead"
            : "deal";
        var code = !string.IsNullOrWhiteSpace(request.Code)
            ? request.Code.Trim()
            : $"{entityType}.custom_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}";

        CrmPipeline? template = null;
        if (!string.IsNullOrWhiteSpace(request.CloneFromIdOrCode))
        {
            template = await PipelineCommandResolutionHelper.ResolvePipelineAsync(
                _pipelineRepository,
                _idEncryption,
                request.CloneFromIdOrCode,
                ct
            );
            if (template is null || template.IsDeleted || template.TenantId != tenantId)
            {
                return Error.NotFound(
                    "CRM_PIPELINE_NOT_FOUND",
                    $"Template pipeline '{request.CloneFromIdOrCode}' was not found."
                );
            }
        }

        var accessMode = string.Equals(
            request.AccessMode,
            "Restricted",
            StringComparison.OrdinalIgnoreCase
        )
            ? CrmPipelineAccessMode.Restricted
            : template?.AccessMode ?? CrmPipelineAccessMode.Standard;

        var pipelineId = Guid.NewGuid();
        var pipeline = new CrmPipeline
        {
            Id = pipelineId,
            TenantId = tenantId,
            Key = code,
            EntityType = template?.EntityType ?? entityType,
            IsDefault = false,
            AccessMode = accessMode,
            NameEn = request.NameEn.Trim(),
            NameAr = request.NameAr?.Trim() ?? request.NameEn.Trim(),
            PropertiesJson = request.PropertiesJson ?? template?.PropertiesJson,
            TransitionsJson = request.TransitionsJson ?? template?.TransitionsJson,
            Version = 1,
        };

        if (request.Stages is { Count: >= 2 })
        {
            foreach (var s in request.Stages.OrderBy(x => x.SortOrder))
            {
                pipeline.Stages.Add(
                    new CrmPipelineStage
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        PipelineId = pipelineId,
                        StageKey = s.StageKey.Trim(),
                        SortOrder = s.SortOrder,
                        LabelEn = s.LabelEn.Trim(),
                        LabelAr = s.LabelAr?.Trim(),
                        ProbabilityPercent = s.ProbabilityPercent,
                        RequiredExitFieldsJson = s.RequiredExitFields is { Count: > 0 }
                            ? JsonSerializer.Serialize(s.RequiredExitFields)
                            : null,
                        StatusCategory = s.StatusCategory ?? "in_progress",
                        SlaTargetDays = s.SlaTargetDays,
                        CanvasX = s.CanvasX,
                        CanvasY = s.CanvasY,
                        PropertiesJson = s.PropertiesJson,
                        TriggerDealConversion = s.TriggerDealConversion ?? false,
                    }
                );
            }
        }
        else if (template is not null && template.Stages.Count >= 2)
        {
            foreach (var s in template.Stages.OrderBy(x => x.SortOrder))
            {
                pipeline.Stages.Add(
                    new CrmPipelineStage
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
                        TriggerDealConversion = s.TriggerDealConversion,
                    }
                );
            }
        }
        else
        {
            pipeline.Stages.Add(
                new CrmPipelineStage
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PipelineId = pipelineId,
                    StageKey = entityType == "lead" ? "lead.new" : "default.discovery",
                    SortOrder = 1,
                    LabelEn = entityType == "lead" ? "New" : "Discovery",
                    LabelAr = entityType == "lead" ? "جديد" : "استكشاف",
                    ProbabilityPercent = 20,
                    StatusCategory = "todo",
                }
            );
            pipeline.Stages.Add(
                new CrmPipelineStage
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PipelineId = pipelineId,
                    StageKey = entityType == "lead" ? "lead.converted" : "default.proposal",
                    SortOrder = 2,
                    LabelEn = entityType == "lead" ? "Converted" : "Proposal & Closing",
                    LabelAr = entityType == "lead" ? "تم التحويل" : "العرض والإغلاق",
                    ProbabilityPercent = entityType == "lead" ? 100 : 80,
                    StatusCategory = entityType == "lead" ? "done" : "in_progress",
                    TriggerDealConversion = entityType == "lead",
                }
            );
        }

        if (!string.IsNullOrWhiteSpace(pipeline.TransitionsJson))
        {
            UpdateDefaultPipelineCommandHandler.SynchronizeRelationalTransitions(
                pipeline,
                tenantId,
                pipeline.TransitionsJson
            );
        }

        await _pipelineRepository.AddAsync(pipeline, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result<PipelineDefinitionDto>.Success(
            GetAllPipelinesQueryHandler.MapPipeline(pipeline, _idEncryption)
        );
    }
}
