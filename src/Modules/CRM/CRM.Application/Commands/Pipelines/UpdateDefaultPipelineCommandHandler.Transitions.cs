using System.Text.Json;
using CRM.Domain.Entities;

namespace CRM.Application.Commands.Pipelines;

/// <summary>
/// Relational transition synchronization for <see cref="UpdateDefaultPipelineCommandHandler"/>.
/// </summary>
public sealed partial class UpdateDefaultPipelineCommandHandler
{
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
}
