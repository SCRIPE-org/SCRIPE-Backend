using System.Text.Json;
using Core.Application.Common;
using CRM.Application.Common;
using CRM.Application.DTOs.Pipelines;
using CRM.Domain.Constants;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Pipelines;

/// <summary>
/// DTO mapping, idempotent replay, and payload hashing helpers for <see cref="UpdateDefaultPipelineCommandHandler"/>.
/// </summary>
public sealed partial class UpdateDefaultPipelineCommandHandler
{
    private PipelineDefinitionDto MapPipelineToDto(CrmPipeline pipeline, int proposalSortOrder)
    {
        var stages = pipeline.Stages.OrderBy(s => s.SortOrder).ToList();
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
                    StageId: _idEncryption.Encrypt(s.Id),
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
    }

    private async Task<Result<PipelineDefinitionDto>> RehydrateReplayResponseAsync(
        CrmIdempotencyReceipt receipt,
        CancellationToken ct
    )
    {
        if (_idempotencyStore is not null)
        {
            await _idempotencyStore.UpdateReplayAsync(receipt.Id, DateTime.UtcNow, ct);
        }

        var cachedDto = CrmIdempotencyHelper.TryDeserializeSnapshot<PipelineDefinitionDto>(
            receipt.ResponsePayloadJson
        );
        if (cachedDto is not null)
        {
            return Result.Replay(cachedDto);
        }

        var existingPipeline = await _pipelineRepository.GetDefaultPipelineAsync(ct);
        if (existingPipeline is not null)
        {
            var proposalStage = existingPipeline.Stages.FirstOrDefault(s =>
                string.Equals(
                    s.StageKey,
                    DefaultStageKeys.Proposal,
                    StringComparison.OrdinalIgnoreCase
                )
            );
            return Result.Replay(MapPipelineToDto(existingPipeline, proposalStage?.SortOrder ?? 4));
        }

        return Error.NotFound("CRM_PIPELINE_NOT_FOUND", "Default pipeline was not found.");
    }

    private static string ComputePayloadHash(UpdateDefaultPipelineCommand request)
    {
        var stagesSignature = request.Stages is null
            ? string.Empty
            : string.Join(
                ";",
                request
                    .Stages.OrderBy(s => s.StageKey, StringComparer.OrdinalIgnoreCase)
                    .Select(s =>
                        string.Join(
                            ":",
                            s.StageKey?.Trim().ToLowerInvariant() ?? string.Empty,
                            s.SortOrder.ToString(System.Globalization.CultureInfo.InvariantCulture),
                            s.LabelEn?.Trim() ?? string.Empty,
                            s.LabelAr?.Trim() ?? string.Empty,
                            s.ProbabilityPercent?.ToString(
                                System.Globalization.CultureInfo.InvariantCulture
                            ) ?? string.Empty,
                            s.RequiredExitFields is null
                                ? string.Empty
                                : string.Join(
                                    ",",
                                    s.RequiredExitFields.OrderBy(
                                        f => f,
                                        StringComparer.OrdinalIgnoreCase
                                    )
                                )
                        )
                    )
            );

        var raw = string.IsNullOrWhiteSpace(request.TransitionsJson)
            ? string.Join(
                "|",
                request.NameEn?.Trim() ?? string.Empty,
                request.NameAr?.Trim() ?? string.Empty,
                stagesSignature
            )
            : string.Join(
                "|",
                request.NameEn?.Trim() ?? string.Empty,
                request.NameAr?.Trim() ?? string.Empty,
                stagesSignature,
                request.TransitionsJson.Trim()
            );

        return CrmIdempotencyHelper.ComputeSha256(raw);
    }
}
