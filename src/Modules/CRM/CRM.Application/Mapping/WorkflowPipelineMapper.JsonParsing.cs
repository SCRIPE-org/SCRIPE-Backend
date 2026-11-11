using System.Text.Json;
using CRM.Application.DTOs.Workflows;

namespace CRM.Application.Mapping;

/// <summary>
/// Represents WorkflowPipelineMapper in the CRM module.
/// </summary>
public static partial class WorkflowPipelineMapper
{
    private static readonly string[] DirectRuleConfigKeys =
    [
        "permissions",
        "permission",
        "principals",
        "approverRoles",
        "approverRole",
        "allowedPrincipals",
        "roles",
        "role",
        "conditionsJson",
        "conditionJoin",
        "tier1MinAmount",
        "tier1Roles",
        "tier2MinAmount",
        "tier2Roles",
        "quorum",
        "fieldKey",
        "operator",
        "value",
        "fields",
        "minAmount",
        "requiredRole",
        "requiredRoles",
        "requiredStageKey",
        "requiredStageKeys",
        "taskSubject",
        "dueInDays",
        "eventKey",
        "playbookTasks",
    ];

    private static readonly string[] PermissionAndRoleParamKeys =
    [
        "permission",
        "permissions",
        "role",
        "roles",
        "principals",
        "approverRoles",
        "approverRole",
        "allowedPrincipals",
        "tier1Roles",
        "tier2Roles",
    ];

    private static void CollectReferencedPermissions(
        IReadOnlyDictionary<string, string>? parms,
        HashSet<string> referencedPermissions
    )
    {
        if (parms is null)
        {
            return;
        }

        foreach (var key in PermissionAndRoleParamKeys)
        {
            if (parms.TryGetValue(key, out var raw) && !string.IsNullOrWhiteSpace(raw))
            {
                foreach (
                    var token in raw.Split(
                        ',',
                        StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                    )
                )
                {
                    if (!string.IsNullOrWhiteSpace(token))
                    {
                        referencedPermissions.Add(token);
                    }
                }
            }
        }
    }

    private static List<WorkflowTransitionSpec> ParseTransitionsFromJson(
        string? transitionsJson,
        HashSet<string> referencedPermissions
    )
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
                var to =
                    elem.TryGetProperty("toStageKey", out var tProp)
                    && tProp.ValueKind == JsonValueKind.String
                        ? tProp.GetString()
                        : null;
                if (string.IsNullOrWhiteSpace(to))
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
                    elem.TryGetProperty("fromStageKey", out var fProp)
                    && fProp.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(fProp.GetString())
                )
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

                var trId =
                    elem.TryGetProperty("id", out var idProp)
                    && idProp.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(idProp.GetString())
                        ? idProp.GetString()!
                        : $"tr-{to.Trim()}-{string.Join("-", fromKeys)}-{idx++}";
                var nameEn =
                    elem.TryGetProperty("nameEn", out var neProp)
                    && neProp.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(neProp.GetString())
                        ? neProp.GetString()!
                        : $"{string.Join(", ", fromKeys)} -> {to}";
                var nameAr =
                    elem.TryGetProperty("nameAr", out var naProp)
                    && naProp.ValueKind == JsonValueKind.String
                        ? naProp.GetString()
                        : null;
                var domainEventKey =
                    elem.TryGetProperty("domainEventKey", out var deProp)
                    && deProp.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(deProp.GetString())
                        ? deProp.GetString()!
                        : "GenericEvent";
                var sourcePort =
                    elem.TryGetProperty("sourcePort", out var spProp) && spProp.ValueKind == JsonValueKind.String
                        ? spProp.GetString()
                        : elem.TryGetProperty("sourceHandle", out var shProp) && shProp.ValueKind == JsonValueKind.String
                            ? shProp.GetString()
                            : null;
                var targetPort =
                    elem.TryGetProperty("targetPort", out var tpProp) && tpProp.ValueKind == JsonValueKind.String
                        ? tpProp.GetString()
                        : elem.TryGetProperty("targetHandle", out var thProp) && thProp.ValueKind == JsonValueKind.String
                            ? thProp.GetString()
                            : null;

                var allowRollback = true;
                var ruleSpecs = new List<WorkflowRuleSpec>();

                if (
                    elem.TryGetProperty("rules", out var rulesObj)
                    && rulesObj.ValueKind == JsonValueKind.Object
                )
                {
                    if (
                        rulesObj.TryGetProperty("allowRollback", out var rbProp)
                        && rbProp.ValueKind == JsonValueKind.False
                    )
                    {
                        allowRollback = false;
                    }
                    if (
                        rulesObj.TryGetProperty("requiredPermission", out var permProp)
                        && permProp.ValueKind == JsonValueKind.String
                        && !string.IsNullOrWhiteSpace(permProp.GetString())
                    )
                    {
                        var perm = permProp.GetString()!.Trim();
                        referencedPermissions.Add(perm);
                        ruleSpecs.Add(
                            new WorkflowRuleSpec(
                                "Restrict",
                                "restrict.roles_permissions",
                                new Dictionary<string, string> { ["permission"] = perm }
                            )
                        );
                    }
                    if (
                        rulesObj.TryGetProperty("promptForComment", out var pfcProp)
                        && pfcProp.ValueKind == JsonValueKind.True
                    )
                    {
                        ruleSpecs.Add(
                            new WorkflowRuleSpec("RequestInput", "input.require_reason_and_note")
                        );
                    }
                    if (
                        rulesObj.TryGetProperty("requireVerifiedParty", out var rvpProp)
                        && rvpProp.ValueKind == JsonValueKind.True
                    )
                    {
                        ruleSpecs.Add(
                            new WorkflowRuleSpec("ValidateDetails", "validate.verified_party")
                        );
                    }
                    if (
                        rulesObj.TryGetProperty("triggerDealConversion", out var tdcProp)
                        && tdcProp.ValueKind == JsonValueKind.True
                    )
                    {
                        ruleSpecs.Add(
                            new WorkflowRuleSpec("PerformAction", "action.convert_lead_to_deal")
                        );
                    }
                    var promptFieldList = new List<string>();
                    if (rulesObj.TryGetProperty("promptFields", out var pfProp) && pfProp.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var f in pfProp.EnumerateArray())
                        {
                            if (f.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(f.GetString()))
                                promptFieldList.Add(f.GetString()!.Trim());
                        }
                    }
                    if (rulesObj.TryGetProperty("requiredFieldKeys", out var rfkProp) && rfkProp.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var f in rfkProp.EnumerateArray())
                        {
                            if (f.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(f.GetString()))
                            {
                                var val = f.GetString()!.Trim();
                                if (!promptFieldList.Contains(val, StringComparer.OrdinalIgnoreCase))
                                    promptFieldList.Add(val);
                            }
                        }
                    }
                    if (promptFieldList.Count > 0)
                    {
                        ruleSpecs.Add(
                            new WorkflowRuleSpec(
                                "RequestInput",
                                "input.prompt_fields",
                                new Dictionary<string, string> { ["fields"] = string.Join(",", promptFieldList) }
                            )
                        );
                    }
                    if (
                        (rulesObj.TryGetProperty("requireEstimatedAmountPositive", out var reapProp) && reapProp.ValueKind == JsonValueKind.True)
                        || (rulesObj.TryGetProperty("requireTargetCloseDate", out var rtcdProp) && rtcdProp.ValueKind == JsonValueKind.True)
                    )
                    {
                        ruleSpecs.Add(
                            new WorkflowRuleSpec("ValidateDetails", "validate.financial_forecast")
                        );
                    }
                }

                if (
                    elem.TryGetProperty("catalogRules", out var catArr)
                    && catArr.ValueKind == JsonValueKind.Array
                )
                {
                    foreach (var cItem in catArr.EnumerateArray())
                    {
                        var rtk =
                            cItem.TryGetProperty("ruleTypeKey", out var rtkProp)
                            && rtkProp.ValueKind == JsonValueKind.String
                                ? rtkProp.GetString()
                                : null;
                        if (string.IsNullOrWhiteSpace(rtk))
                        {
                            continue;
                        }
                        var cat =
                            cItem.TryGetProperty("category", out var catProp)
                            && catProp.ValueKind == JsonValueKind.String
                            && !string.IsNullOrWhiteSpace(catProp.GetString())
                                ? catProp.GetString()!
                                : "ValidateDetails";

                        Dictionary<string, string>? parms = null;
                        if (
                            cItem.TryGetProperty("config", out var cfgObj)
                            && cfgObj.ValueKind == JsonValueKind.Object
                        )
                        {
                            parms = ParseRuleParams(cfgObj.GetRawText());
                        }
                        else if (
                            cItem.TryGetProperty("configJson", out var cfgStr)
                            && cfgStr.ValueKind == JsonValueKind.String
                        )
                        {
                            parms = ParseRuleParams(cfgStr.GetString());
                        }
                        else if (
                            cItem.TryGetProperty("configurationJson", out var cfgStr2)
                            && cfgStr2.ValueKind == JsonValueKind.String
                        )
                        {
                            parms = ParseRuleParams(cfgStr2.GetString());
                        }
                        else if (
                            cItem.TryGetProperty("parameters", out var parmsObj)
                            && parmsObj.ValueKind == JsonValueKind.Object
                        )
                        {
                            parms = ParseRuleParams(parmsObj.GetRawText());
                        }

                        foreach (var directKey in DirectRuleConfigKeys)
                        {
                            if (
                                cItem.TryGetProperty(directKey, out var directProp)
                                && directProp.ValueKind
                                    is not JsonValueKind.Null
                                        and not JsonValueKind.Undefined
                            )
                            {
                                parms ??= new Dictionary<string, string>(
                                    StringComparer.OrdinalIgnoreCase
                                );
                                if (!parms.ContainsKey(directKey))
                                {
                                    parms[directKey] = ExtractJsonPropertyValue(
                                        directKey,
                                        directProp
                                    );
                                }
                            }
                        }

                        NormalizeRuleParamAliases(parms);
                        CollectReferencedPermissions(parms, referencedPermissions);

                        ruleSpecs.Add(new WorkflowRuleSpec(cat, rtk.Trim(), parms));
                    }
                }

                list.Add(
                    new WorkflowTransitionSpec(
                        Id: trId,
                        NameEn: nameEn,
                        NameAr: nameAr,
                        FromStageKeys: fromKeys,
                        ToStageKey: to.Trim(),
                        DomainEventKey: domainEventKey,
                        AllowRollback: allowRollback,
                        Rules: ruleSpecs,
                        SourcePort: sourcePort,
                        TargetPort: targetPort
                    )
                );
            }
        }
        catch (JsonException)
        {
            // Ignore malformed JSON
        }

        return list;
    }
}
