using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Abstractions;
using CRM.Application.DTOs.Pipelines;
using CRM.Domain.Constants;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;

namespace CRM.Application.Queries.Pipelines;

/// <summary>
/// Handler for <see cref="GetAllPipelinesQuery"/>.
/// </summary>
public sealed class GetAllPipelinesQueryHandler
    : IRequestHandler<GetAllPipelinesQuery, Result<IReadOnlyList<PipelineDefinitionDto>>>
{
    private readonly ICrmPipelineRepository _pipelineRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICrmRecordVisibilityPolicy? _visibilityPolicy;

    public GetAllPipelinesQueryHandler(
        ICrmPipelineRepository pipelineRepository,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICrmRecordVisibilityPolicy? visibilityPolicy = null
    )
    {
        _pipelineRepository = pipelineRepository;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _visibilityPolicy = visibilityPolicy;
    }

    public async Task<Result<IReadOnlyList<PipelineDefinitionDto>>> Handle(
        GetAllPipelinesQuery request,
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
            !_currentUser.IsSystemProtectedUser
            && !_currentUser.HasPermission("crm.pipelines.read")
        )
        {
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "Missing required permission: crm.pipelines.read."
            );
        }

        var pipelines = await _pipelineRepository.GetAllPipelinesAsync(ct);

        if (pipelines.Count == 0)
        {
            await _pipelineRepository.EnsureSeedCatalogAsync(tenantId.Value, ct);
            pipelines = await _pipelineRepository.GetAllPipelinesAsync(ct);
        }

        if (
            !_currentUser.IsSystemProtectedUser
            && !_currentUser.HasPermission("crm.pipelines.restricted.override")
            && _visibilityPolicy is not null
            && _currentUser.Id.HasValue
            && _currentUser.Id.Value != Guid.Empty
        )
        {
            var grants = await _visibilityPolicy.ResolveActiveGrantsAsync(
                tenantId.Value,
                _currentUser.Id.Value,
                DateTime.UtcNow,
                CrmGrantEntityType.Opportunity,
                ct
            );
            var accessible = grants.AccessiblePipelineIds;
            pipelines = pipelines
                .Where(p =>
                    p.AccessMode != CrmPipelineAccessMode.Restricted
                    || (accessible is not null && accessible.Contains(p.Id))
                )
                .ToList();
        }

        IReadOnlyList<PipelineDefinitionDto> dtos = pipelines
            .Select(p => MapPipeline(p, _idEncryption))
            .ToList();
        return Result<IReadOnlyList<PipelineDefinitionDto>>.Success(dtos);
    }

    public static PipelineDefinitionDto MapPipeline(
        CrmPipeline pipeline,
        IIdEncryptionService idEncryption
    )
    {
        var stages = pipeline.Stages.OrderBy(s => s.SortOrder).ToList();
        var proposalStage = stages.FirstOrDefault(s =>
            string.Equals(s.StageKey, DefaultStageKeys.Proposal, StringComparison.OrdinalIgnoreCase)
        )
            ?? stages.FirstOrDefault(s =>
                !string.IsNullOrWhiteSpace(s.RequiredExitFieldsJson)
                && s.RequiredExitFieldsJson.Contains(
                    "\"canonicalContactId\"",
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
                        requiredExitFields = JsonSerializer.Deserialize<List<string>>(
                            s.RequiredExitFieldsJson
                        ) ?? new List<string>();
                    }
                    catch
                    {
                        requiredExitFields = new List<string>();
                    }
                }

                var stageRowVersion =
                    s.RowVersion != null ? Convert.ToBase64String(s.RowVersion) : string.Empty;
                return new PipelineStageConfigDto(
                    StageId: idEncryption.Encrypt(s.Id),
                    StageKey: s.StageKey,
                    SortOrder: s.SortOrder,
                    LabelEn: s.LabelEn,
                    LabelAr: s.LabelAr,
                    ProbabilityPercent: s.ProbabilityPercent,
                    RequiredExitFields: requiredExitFields,
                    RequiresVerifiedContact: s.RequiresVerifiedContact(proposalSortOrder),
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

        return new PipelineDefinitionDto(
            PipelineId: idEncryption.Encrypt(pipeline.Id),
            Code: pipeline.Key,
            NameEn: pipeline.NameEn,
            NameAr: pipeline.NameAr,
            Version: pipeline.Version,
            RowVersion: pipelineRowVersion,
            Stages: stageDtos,
            TransitionsJson: pipeline.TransitionsJson,
            EntityType: pipeline.EntityType,
            IsDefault: pipeline.IsDefault,
            PropertiesJson: pipeline.PropertiesJson,
            AccessMode: pipeline.AccessMode.ToString()
        );
    }
}
