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

    internal static void SynchronizeRelationalTransitions(
        CrmPipeline pipeline,
        Guid tenantId,
        string transitionsJson
    )
    {
        pipeline.Transitions.Clear();

        if (string.IsNullOrWhiteSpace(transitionsJson))
        {
            return;
        }

        try
        {
            using var doc = JsonDocument.Parse(transitionsJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
            {
                return;
            }

            foreach (var elem in doc.RootElement.EnumerateArray())
            {
                var toStageKey =
                    elem.TryGetProperty("toStageKey", out var toProp)
                    && toProp.ValueKind == JsonValueKind.String
                        ? toProp.GetString()
                        : null;
                if (string.IsNullOrWhiteSpace(toStageKey))
                {
                    continue;
                }

                var fromKeys = new List<string>();
                if (
                    elem.TryGetProperty("fromStageKeys", out var fArr)
                    && fArr.ValueKind == JsonValueKind.Array
                )
                {
                    foreach (var item in fArr.EnumerateArray())
                    {
                        if (
                            item.ValueKind == JsonValueKind.String
                            && !string.IsNullOrWhiteSpace(item.GetString())
                        )
                        {
                            fromKeys.Add(item.GetString()!);
                        }
                    }
                }
                if (
                    fromKeys.Count == 0
                    && elem.TryGetProperty("fromStageKey", out var fProp)
                    && fProp.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(fProp.GetString())
                )
                {
                    fromKeys.Add(fProp.GetString()!);
                }
                if (fromKeys.Count == 0)
                {
                    continue;
                }

                var nameEn =
                    elem.TryGetProperty("nameEn", out var neProp)
                    && neProp.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(neProp.GetString())
                        ? neProp.GetString()!.Trim()
                        : $"{string.Join(", ", fromKeys)} -> {toStageKey}";
                var nameAr =
                    elem.TryGetProperty("nameAr", out var naProp)
                    && naProp.ValueKind == JsonValueKind.String
                        ? naProp.GetString()?.Trim()
                        : null;
                var direction =
                    elem.TryGetProperty("direction", out var dirProp)
                    && dirProp.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(dirProp.GetString())
                        ? dirProp.GetString()!.Trim()
                        : "forward";
                var sourcePort =
                    elem.TryGetProperty("sourcePort", out var spProp)
                    && spProp.ValueKind == JsonValueKind.String
                        ? spProp.GetString()
                        : elem.TryGetProperty("sourceHandle", out var shProp)
                            && shProp.ValueKind == JsonValueKind.String
                                ? shProp.GetString()
                                : null;
                var targetPort =
                    elem.TryGetProperty("targetPort", out var tpProp)
                    && tpProp.ValueKind == JsonValueKind.String
                        ? tpProp.GetString()
                        : elem.TryGetProperty("targetHandle", out var thProp)
                            && thProp.ValueKind == JsonValueKind.String
                                ? thProp.GetString()
                                : null;
                var domainEventKey =
                    elem.TryGetProperty("domainEventKey", out var deProp)
                    && deProp.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(deProp.GetString())
                        ? deProp.GetString()!.Trim()
                        : "GenericEvent";
                var triggersJson =
                    elem.TryGetProperty("triggers", out var trigProp)
                    && trigProp.ValueKind == JsonValueKind.Array
                        ? trigProp.GetRawText()
                        : null;
                var propertiesJson =
                    elem.TryGetProperty("properties", out var propsProp)
                    && propsProp.ValueKind == JsonValueKind.Object
                        ? propsProp.GetRawText()
                        : null;

                var transitionId = Guid.NewGuid();
                if (
                    elem.TryGetProperty("id", out var idProp)
                    && idProp.ValueKind == JsonValueKind.String
                    && Guid.TryParse(idProp.GetString(), out var parsedTrId)
                )
                {
                    transitionId = parsedTrId;
                }
                var transitionEntity = new CrmPipelineTransition
                {
                    Id = transitionId,
                    TenantId = tenantId,
                    PipelineId = pipeline.Id,
                    NameEn = nameEn,
                    NameAr = nameAr,
                    FromStageKeysJson = JsonSerializer.Serialize(fromKeys),
                    ToStageKey = toStageKey.Trim(),
                    Direction = direction,
                    SourcePort = sourcePort,
                    TargetPort = targetPort,
                    DomainEventKey = domainEventKey,
                    TriggersJson = triggersJson,
                    PropertiesJson = propertiesJson,
                };

                if (
                    elem.TryGetProperty("catalogRules", out var catRules)
                    && catRules.ValueKind == JsonValueKind.Array
                )
                {
                    var sortIdx = 1;
                    foreach (var ruleElem in catRules.EnumerateArray())
                    {
                        var ruleTypeKey =
                            ruleElem.TryGetProperty("ruleTypeKey", out var rtkProp)
                            && rtkProp.ValueKind == JsonValueKind.String
                                ? rtkProp.GetString()
                                : null;
                        if (string.IsNullOrWhiteSpace(ruleTypeKey))
                        {
                            continue;
                        }

                        var category =
                            ruleElem.TryGetProperty("category", out var catProp)
                            && catProp.ValueKind == JsonValueKind.String
                            && !string.IsNullOrWhiteSpace(catProp.GetString())
                                ? catProp.GetString()!.Trim()
                                : "ValidateDetails";
                        var titleEn =
                            ruleElem.TryGetProperty("titleEn", out var teProp)
                            && teProp.ValueKind == JsonValueKind.String
                                ? teProp.GetString() ?? ruleTypeKey
                                : ruleTypeKey;
                        var titleAr =
                            ruleElem.TryGetProperty("titleAr", out var taProp)
                            && taProp.ValueKind == JsonValueKind.String
                                ? taProp.GetString()
                                : null;
                        var configJson =
                            ruleElem.TryGetProperty("configJson", out var cfgProp)
                            && cfgProp.ValueKind == JsonValueKind.String
                            && !string.IsNullOrWhiteSpace(cfgProp.GetString())
                                ? cfgProp.GetString()!
                                : "{}";

                        transitionEntity.Rules.Add(
                            new CrmPipelineRule
                            {
                                Id = Guid.NewGuid(),
                                TenantId = tenantId,
                                TransitionId = transitionId,
                                Category = category,
                                RuleTypeKey = ruleTypeKey.Trim(),
                                TitleEn = titleEn,
                                TitleAr = titleAr,
                                ConfigurationJson = configJson,
                                SortOrder = sortIdx++,
                            }
                        );
                    }
                }

                pipeline.Transitions.Add(transitionEntity);
            }
        }
        catch (JsonException)
        {
            // Ignore malformed JSON during relational sync
        }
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
