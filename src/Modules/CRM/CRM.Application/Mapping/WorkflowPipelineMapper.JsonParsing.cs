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
                var direction =
                    elem.TryGetProperty("direction", out var dirProp)
                    && dirProp.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(dirProp.GetString())
                        ? dirProp.GetString()!.Trim()
                        : "forward";

                var ruleSpecs = ParseTransitionRules(
                    elem,
                    referencedPermissions,
                    out var allowRollback
                );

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
                        TargetPort: targetPort,
                        Direction: direction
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
