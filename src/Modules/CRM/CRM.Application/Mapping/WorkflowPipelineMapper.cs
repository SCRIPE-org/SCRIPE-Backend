using System.Text.Json;
using CRM.Application.Abstractions;
using CRM.Application.DTOs.Workflows;
using CRM.Domain.Entities;

namespace CRM.Application.Mapping;

/// <summary>
/// Maps relational <see cref="CrmPipeline"/>, <see cref="CrmPipelineStage"/>, <see cref="CrmPipelineTransition"/>,
/// and <see cref="CrmPipelineRule"/> entities (plus <see cref="CrmPipeline.TransitionsJson"/>) into <see cref="WorkflowDefinitionSpec"/>
/// for evaluation by <see cref="IWorkflowEngine"/>.
/// </summary>
public static partial class WorkflowPipelineMapper
{
    public static bool HasConfiguredTransitions(CrmPipeline pipeline)
    {
        if (pipeline.Transitions is { Count: > 0 })
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(pipeline.TransitionsJson))
        {
            return false;
        }

        try
        {
            using var doc = JsonDocument.Parse(pipeline.TransitionsJson);
            return doc.RootElement.ValueKind == JsonValueKind.Array
                && doc.RootElement.GetArrayLength() > 0;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public static WorkflowDefinitionSpec BuildSpec(
        CrmPipeline pipeline,
        IReadOnlyList<CrmPipelineStage> stages,
        out HashSet<string> referencedPermissions
    )
    {
        referencedPermissions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var stageSpecs = stages
            .Select(s =>
            {
                IReadOnlyList<string>? exitFields = null;
                if (!string.IsNullOrWhiteSpace(s.RequiredExitFieldsJson))
                {
                    try
                    {
                        exitFields = JsonSerializer.Deserialize<List<string>>(
                            s.RequiredExitFieldsJson
                        );
                    }
                    catch (JsonException)
                    {
                        exitFields = null;
                    }
                }

                var stageProps = ParseRuleParams(s.PropertiesJson);

                return new WorkflowStageSpec(
                    StageKey: s.StageKey,
                    SortOrder: s.SortOrder,
                    StatusCategory: s.StatusCategory ?? "in_progress",
                    LabelEn: s.LabelEn,
                    LabelAr: s.LabelAr,
                    ProbabilityPercent: s.ProbabilityPercent ?? 50,
                    SlaTargetDays: s.SlaTargetDays ?? 0,
                    TriggersDealConversion: s.TriggerDealConversion,
                    RequiredExitFields: exitFields,
                    Properties: stageProps
                );
            })
            .ToList();

        var transitions = new List<WorkflowTransitionSpec>();
        var jsonTransitions = ParseTransitionsFromJson(
            pipeline.TransitionsJson,
            referencedPermissions
        );

        if (pipeline.Transitions is { Count: > 0 })
        {
            foreach (var relTr in pipeline.Transitions)
            {
                var fromKeys = ParseStringArray(relTr.FromStageKeysJson);
                if (fromKeys.Count == 0 || string.IsNullOrWhiteSpace(relTr.ToStageKey))
                {
                    continue;
                }

                var ruleSpecs = new List<WorkflowRuleSpec>();
                if (relTr.Rules is { Count: > 0 })
                {
                    foreach (var relRule in relTr.Rules.OrderBy(r => r.SortOrder))
                    {
                        var parms = ParseRuleParams(relRule.ConfigurationJson);
                        CollectReferencedPermissions(parms, referencedPermissions);
                        ruleSpecs.Add(
                            new WorkflowRuleSpec(
                                Category: relRule.Category,
                                RuleTypeKey: relRule.RuleTypeKey,
                                Parameters: parms
                            )
                        );
                    }
                }

                var matchingJson = jsonTransitions.FirstOrDefault(jt =>
                    string.Equals(
                        jt.ToStageKey,
                        relTr.ToStageKey,
                        StringComparison.OrdinalIgnoreCase
                    )
                    && jt.FromStageKeys.Any(fk =>
                        fromKeys.Contains(fk, StringComparer.OrdinalIgnoreCase)
                    )
                );

                var allowRollback = matchingJson?.AllowRollback ?? true;
                if (matchingJson?.Rules is { Count: > 0 })
                {
                    foreach (var jr in matchingJson.Rules)
                    {
                        if (
                            !ruleSpecs.Any(r =>
                                string.Equals(
                                    r.RuleTypeKey,
                                    jr.RuleTypeKey,
                                    StringComparison.OrdinalIgnoreCase
                                )
                            )
                        )
                        {
                            ruleSpecs.Add(jr);
                        }
                    }
                }

                transitions.Add(
                    new WorkflowTransitionSpec(
                        Id: relTr.Id.ToString(),
                        NameEn: relTr.NameEn,
                        NameAr: relTr.NameAr,
                        FromStageKeys: fromKeys,
                        ToStageKey: relTr.ToStageKey,
                        DomainEventKey: relTr.DomainEventKey,
                        AllowRollback: allowRollback,
                        Rules: ruleSpecs,
                        Properties: ParseRuleParams(relTr.PropertiesJson)
                    )
                );
            }
        }
        else
        {
            transitions.AddRange(jsonTransitions);
        }

        return new WorkflowDefinitionSpec(
            Id: pipeline.Id.ToString(),
            Code: pipeline.Key,
            EntityType: pipeline.EntityType,
            NameEn: pipeline.NameEn,
            NameAr: pipeline.NameAr,
            Version: pipeline.Version,
            Stages: stageSpecs,
            Transitions: transitions,
            Properties: ParseRuleParams(pipeline.PropertiesJson)
        );
    }
}
