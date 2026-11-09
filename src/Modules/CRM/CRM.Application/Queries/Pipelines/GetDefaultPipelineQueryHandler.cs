using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.DTOs.Pipelines;
using CRM.Domain.Constants;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Queries.Pipelines;

/// <summary>
/// Query handler retrieving the tenant's default commercial pipeline definition with all 5 active stages.
/// </summary>
public sealed class GetDefaultPipelineQueryHandler
    : IRequestHandler<GetDefaultPipelineQuery, Result<PipelineDefinitionDto>>
{
    private readonly ICrmPipelineRepository _pipelineRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;

    public GetDefaultPipelineQueryHandler(
        ICrmPipelineRepository pipelineRepository,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption
    )
    {
        _pipelineRepository = pipelineRepository;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
    }

    public async Task<Result<PipelineDefinitionDto>> Handle(
        GetDefaultPipelineQuery request,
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
            && !_currentUser.HasPermission("crm.pipelines.read")
        )
        {
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "Missing required permission: crm.pipelines.read."
            );
        }

        var pipeline =
            await _pipelineRepository.GetDefaultPipelineAsync(ct)
            ?? await _pipelineRepository.GetActivePipelineAsync("deal", ct)
            ?? BuildTransientDefaultPipeline(tenantId.Value);

        var stages = pipeline.Stages.OrderBy(s => s.SortOrder).ToList();
        var proposalStage =
            stages.FirstOrDefault(s =>
                string.Equals(
                    s.StageKey,
                    DefaultStageKeys.Proposal,
                    StringComparison.OrdinalIgnoreCase
                )
            )
            ?? stages.FirstOrDefault(s =>
                !string.IsNullOrWhiteSpace(s.RequiredExitFieldsJson)
                && s.RequiredExitFieldsJson.Contains(
                    "\"partyId\"",
                    StringComparison.OrdinalIgnoreCase
                )
            );
        var proposalSortOrder = proposalStage?.SortOrder ?? int.MaxValue;

        var stageDtos = stages
            .Select(s =>
            {
                var requiredExitFields = new List<string>();
                if (!string.IsNullOrWhiteSpace(s.RequiredExitFieldsJson))
                {
                    try
                    {
                        requiredExitFields =
                            JsonSerializer.Deserialize<List<string>>(s.RequiredExitFieldsJson)
                            ?? new List<string>();
                    }
                    catch
                    {
                        requiredExitFields = new List<string>();
                    }
                }

                var stageRowVersion =
                    s.RowVersion != null ? Convert.ToBase64String(s.RowVersion) : string.Empty;
                return new PipelineStageConfigDto(
                    StageId: _idEncryption.Encrypt(s.Id),
                    StageKey: s.StageKey,
                    SortOrder: s.SortOrder,
                    LabelEn: s.LabelEn,
                    LabelAr: s.LabelAr,
                    ProbabilityPercent: s.ProbabilityPercent,
                    RequiredExitFields: requiredExitFields,
                    RequiresVerifiedParty: s.RequiresVerifiedParty(proposalSortOrder),
                    RowVersion: stageRowVersion,
                    StatusCategory: s.StatusCategory,
                    SlaTargetDays: s.SlaTargetDays,
                    CanvasX: s.CanvasX,
                    CanvasY: s.CanvasY,
                    PropertiesJson: s.PropertiesJson,
                    TriggerDealConversion: s.TriggerDealConversion
                );
            })
            .ToList();

        var pipelineRowVersion =
            pipeline.RowVersion != null
                ? Convert.ToBase64String(pipeline.RowVersion)
                : string.Empty;

        var dto = new PipelineDefinitionDto(
            PipelineId: _idEncryption.Encrypt(pipeline.Id),
            Code: pipeline.Key,
            NameEn: pipeline.NameEn,
            NameAr: pipeline.NameAr,
            Version: pipeline.Version,
            RowVersion: pipelineRowVersion,
            Stages: stageDtos,
            TransitionsJson: pipeline.TransitionsJson,
            EntityType: pipeline.EntityType,
            IsDefault: pipeline.IsDefault,
            PropertiesJson: pipeline.PropertiesJson
        );

        return Result<PipelineDefinitionDto>.Success(dto);
    }

    internal static CRM.Domain.Entities.CrmPipeline BuildTransientDefaultPipeline(Guid tenantId)
    {
        var pipelineId = Guid.NewGuid();
        return new CRM.Domain.Entities.CrmPipeline
        {
            Id = pipelineId,
            TenantId = tenantId,
            Key = "default",
            EntityType = "deal",
            IsDefault = true,
            NameEn = "Standard Commercial Pipeline",
            NameAr = "مسار الصفقات القياسي",
            Stages = new List<CRM.Domain.Entities.CrmPipelineStage>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PipelineId = pipelineId,
                    StageKey = DefaultStageKeys.Discovery,
                    SortOrder = 1,
                    LabelEn = "Discovery",
                    LabelAr = "الاستكشاف",
                    ProbabilityPercent = 10,
                    StatusCategory = "todo",
                    SlaTargetDays = 7,
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PipelineId = pipelineId,
                    StageKey = DefaultStageKeys.Qualification,
                    SortOrder = 2,
                    LabelEn = "Qualification",
                    LabelAr = "التأهيل",
                    ProbabilityPercent = 25,
                    StatusCategory = "in_progress",
                    SlaTargetDays = 10,
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PipelineId = pipelineId,
                    StageKey = DefaultStageKeys.SolutionFit,
                    SortOrder = 3,
                    LabelEn = "Solution Fit",
                    LabelAr = "ملاءمة الحل",
                    ProbabilityPercent = 50,
                    StatusCategory = "in_progress",
                    SlaTargetDays = 14,
                    RequiredExitFieldsJson = "[\"solutionFitConfirmed\"]",
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PipelineId = pipelineId,
                    StageKey = DefaultStageKeys.Proposal,
                    SortOrder = 4,
                    LabelEn = "Proposal",
                    LabelAr = "تقديم العرض",
                    ProbabilityPercent = 75,
                    StatusCategory = "in_progress",
                    SlaTargetDays = 14,
                    RequiredExitFieldsJson = "[\"partyId\",\"estimatedAmount\"]",
                },
                new()
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PipelineId = pipelineId,
                    StageKey = DefaultStageKeys.Negotiation,
                    SortOrder = 5,
                    LabelEn = "Negotiation",
                    LabelAr = "التفاوض",
                    ProbabilityPercent = 90,
                    StatusCategory = "in_progress",
                    SlaTargetDays = 21,
                    RequiredExitFieldsJson = "[\"partyId\",\"targetCloseDate\"]",
                },
            },
        };
    }
}
