using System.Text.Json;
using CRM.Domain.Entities;

namespace CRM.Application.Workflows;

/// <summary>
/// Maps relational <see cref="CrmPipeline"/>, <see cref="CrmPipelineStage"/>, <see cref="CrmPipelineTransition"/>,
/// and <see cref="CrmPipelineRule"/> entities (plus <see cref="CrmPipeline.TransitionsJson"/>) into <see cref="WorkflowDefinitionSpec"/>
/// for evaluation by <see cref="IWorkflowEngine"/>.
/// </summary>
public static class WorkflowPipelineMapper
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
            return doc.RootElement.ValueKind == JsonValueKind.Array && doc.RootElement.GetArrayLength() > 0;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public static WorkflowDefinitionSpec BuildSpec(
        CrmPipeline pipeline,
        IReadOnlyList<CrmPipelineStage> stages,
        out HashSet<string> referencedPermissions)
    {
        referencedPermissions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var stageSpecs = stages.Select(s =>
        {
            IReadOnlyList<string>? exitFields = null;
            if (!string.IsNullOrWhiteSpace(s.RequiredExitFieldsJson))
            {
                try
                {
                    exitFields = JsonSerializer.Deserialize<List<string>>(s.RequiredExitFieldsJson);
                }
                catch (JsonException)
                {
                    exitFields = null;
                }
            }

            return new WorkflowStageSpec(
                StageKey: s.StageKey,
                SortOrder: s.SortOrder,
                StatusCategory: s.StatusCategory ?? "in_progress",
                LabelEn: s.LabelEn,
                LabelAr: s.LabelAr,
                ProbabilityPercent: s.ProbabilityPercent ?? 50,
                SlaTargetDays: s.SlaTargetDays ?? 0,
                TriggersDealConversion: s.TriggerDealConversion,
                RequiredExitFields: exitFields);
        }).ToList();

        var transitions = new List<WorkflowTransitionSpec>();
        var jsonTransitions = ParseTransitionsFromJson(pipeline.TransitionsJson, referencedPermissions);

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
                        if (parms != null)
                        {
                            if (parms.TryGetValue("permission", out var p1) && !string.IsNullOrWhiteSpace(p1))
                                referencedPermissions.Add(p1);
                            if (parms.TryGetValue("role", out var p2) && !string.IsNullOrWhiteSpace(p2))
                                referencedPermissions.Add(p2);
                        }
                        ruleSpecs.Add(new WorkflowRuleSpec(
                            Category: relRule.Category,
                            RuleTypeKey: relRule.RuleTypeKey,
                            Parameters: parms));
                    }
                }

                var matchingJson = jsonTransitions.FirstOrDefault(jt =>
                    string.Equals(jt.ToStageKey, relTr.ToStageKey, StringComparison.OrdinalIgnoreCase) &&
                    jt.FromStageKeys.Any(fk => fromKeys.Contains(fk, StringComparer.OrdinalIgnoreCase)));

                var allowRollback = matchingJson?.AllowRollback ?? true;
                if (matchingJson?.Rules is { Count: > 0 })
                {
                    foreach (var jr in matchingJson.Rules)
                    {
                        if (!ruleSpecs.Any(r => string.Equals(r.RuleTypeKey, jr.RuleTypeKey, StringComparison.OrdinalIgnoreCase)))
                        {
                            ruleSpecs.Add(jr);
                        }
                    }
                }

                transitions.Add(new WorkflowTransitionSpec(
                    Id: relTr.Id.ToString(),
                    NameEn: relTr.NameEn,
                    NameAr: relTr.NameAr,
                    FromStageKeys: fromKeys,
                    ToStageKey: relTr.ToStageKey,
                    DomainEventKey: relTr.DomainEventKey,
                    AllowRollback: allowRollback,
                    Rules: ruleSpecs));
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
            Transitions: transitions);
    }

    private static List<WorkflowTransitionSpec> ParseTransitionsFromJson(
        string? transitionsJson,
        HashSet<string> referencedPermissions)
    {
        var list = new List<WorkflowTransitionSpec>();
        if (string.IsNullOrWhiteSpace(transitionsJson))
        {
            return list;
        }

        try
        {
            using var doc = JsonDocument.Parse(transitionsJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
            {
                return list;
            }

            var idx = 1;
            foreach (var elem in doc.RootElement.EnumerateArray())
            {
                var to = elem.TryGetProperty("toStageKey", out var tProp) && tProp.ValueKind == JsonValueKind.String
                    ? tProp.GetString()
                    : null;
                if (string.IsNullOrWhiteSpace(to))
                {
                    continue;
                }

                var fromKeys = new List<string>();
                if (elem.TryGetProperty("fromStageKeys", out var fArr) && fArr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in fArr.EnumerateArray())
                    {
                        if (item.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(item.GetString()))
                        {
                            fromKeys.Add(item.GetString()!);
                        }
                    }
                }
                if (elem.TryGetProperty("fromStageKey", out var fProp) && fProp.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(fProp.GetString()))
                {
                    if (!fromKeys.Contains(fProp.GetString()!, StringComparer.OrdinalIgnoreCase))
                    {
                        fromKeys.Add(fProp.GetString()!);
                    }
                }

                if (fromKeys.Count == 0)
                {
                    continue;
                }

                var trId = elem.TryGetProperty("id", out var idProp) && idProp.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(idProp.GetString())
                    ? idProp.GetString()!
                    : $"tr-{idx++}";
                var nameEn = elem.TryGetProperty("nameEn", out var neProp) && neProp.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(neProp.GetString())
                    ? neProp.GetString()!
                    : $"{string.Join(", ", fromKeys)} -> {to}";
                var nameAr = elem.TryGetProperty("nameAr", out var naProp) && naProp.ValueKind == JsonValueKind.String
                    ? naProp.GetString()
                    : null;
                var domainEventKey = elem.TryGetProperty("domainEventKey", out var deProp) && deProp.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(deProp.GetString())
                    ? deProp.GetString()!
                    : "GenericEvent";

                var allowRollback = true;
                var ruleSpecs = new List<WorkflowRuleSpec>();

                if (elem.TryGetProperty("rules", out var rulesObj) && rulesObj.ValueKind == JsonValueKind.Object)
                {
                    if (rulesObj.TryGetProperty("allowRollback", out var rbProp) && rbProp.ValueKind == JsonValueKind.False)
                    {
                        allowRollback = false;
                    }
                    if (rulesObj.TryGetProperty("requiredPermission", out var permProp) && permProp.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(permProp.GetString()))
                    {
                        var perm = permProp.GetString()!.Trim();
                        referencedPermissions.Add(perm);
                        ruleSpecs.Add(new WorkflowRuleSpec("Restrict", "restrict.roles_permissions", new Dictionary<string, string> { ["permission"] = perm }));
                    }
                    if (rulesObj.TryGetProperty("promptForComment", out var pfcProp) && pfcProp.ValueKind == JsonValueKind.True)
                    {
                        ruleSpecs.Add(new WorkflowRuleSpec("RequestInput", "input.require_reason_and_note"));
                    }
                    if (rulesObj.TryGetProperty("requireVerifiedParty", out var rvpProp) && rvpProp.ValueKind == JsonValueKind.True)
                    {
                        ruleSpecs.Add(new WorkflowRuleSpec("ValidateDetails", "validate.verified_party"));
                    }
                    if (rulesObj.TryGetProperty("triggerDealConversion", out var tdcProp) && tdcProp.ValueKind == JsonValueKind.True)
                    {
                        ruleSpecs.Add(new WorkflowRuleSpec("PerformAction", "action.convert_lead_to_deal"));
                    }
                }

                if (elem.TryGetProperty("catalogRules", out var catArr) && catArr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var cItem in catArr.EnumerateArray())
                    {
                        var rtk = cItem.TryGetProperty("ruleTypeKey", out var rtkProp) && rtkProp.ValueKind == JsonValueKind.String
                            ? rtkProp.GetString()
                            : null;
                        if (string.IsNullOrWhiteSpace(rtk))
                        {
                            continue;
                        }
                        var cat = cItem.TryGetProperty("category", out var catProp) && catProp.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(catProp.GetString())
                            ? catProp.GetString()!
                            : "ValidateDetails";

                        Dictionary<string, string>? parms = null;
                        if (cItem.TryGetProperty("config", out var cfgObj) && cfgObj.ValueKind == JsonValueKind.Object)
                        {
                            parms = ParseRuleParams(cfgObj.GetRawText());
                        }
                        else if (cItem.TryGetProperty("configJson", out var cfgStr) && cfgStr.ValueKind == JsonValueKind.String)
                        {
                            parms = ParseRuleParams(cfgStr.GetString());
                        }

                        if (parms != null)
                        {
                            if (parms.TryGetValue("permission", out var p1) && !string.IsNullOrWhiteSpace(p1))
                                referencedPermissions.Add(p1);
                            if (parms.TryGetValue("role", out var p2) && !string.IsNullOrWhiteSpace(p2))
                                referencedPermissions.Add(p2);
                        }

                        ruleSpecs.Add(new WorkflowRuleSpec(cat, rtk.Trim(), parms));
                    }
                }

                list.Add(new WorkflowTransitionSpec(
                    Id: trId,
                    NameEn: nameEn,
                    NameAr: nameAr,
                    FromStageKeys: fromKeys,
                    ToStageKey: to.Trim(),
                    DomainEventKey: domainEventKey,
                    AllowRollback: allowRollback,
                    Rules: ruleSpecs));
            }
        }
        catch (JsonException)
        {
            // Ignore malformed JSON
        }

        return list;
    }

    private static List<string> ParseStringArray(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new List<string>();
        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? new List<string>();
        }
        catch (JsonException)
        {
            return new List<string>();
        }
    }

    private static Dictionary<string, string>? ParseRuleParams(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return null;
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                dict[prop.Name] = (prop.Value.ValueKind == JsonValueKind.String
                    ? prop.Value.GetString()
                    : prop.Value.GetRawText()) ?? string.Empty;
            }
            return dict;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
