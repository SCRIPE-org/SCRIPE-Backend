using System.Text.Json;
using CRM.Application.DTOs.Workflows;

namespace CRM.Application.Mapping;

/// <summary>
/// Rule parsing and extraction helpers for <see cref="WorkflowPipelineMapper"/>.
/// </summary>
public static partial class WorkflowPipelineMapper
{
    private static List<WorkflowRuleSpec> ParseTransitionRules(
        JsonElement elem,
        HashSet<string> referencedPermissions,
        out bool allowRollback
    )
    {
        allowRollback = true;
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
                rulesObj.TryGetProperty("requireVerifiedContact", out var rvpProp)
                && rvpProp.ValueKind == JsonValueKind.True
            )
            {
                ruleSpecs.Add(new WorkflowRuleSpec("ValidateDetails", "validate.verified_contact"));
            }
            if (
                rulesObj.TryGetProperty("triggerDealConversion", out var tdcProp)
                && tdcProp.ValueKind == JsonValueKind.True
            )
            {
                ruleSpecs.Add(new WorkflowRuleSpec("PerformAction", "action.convert_lead_to_deal"));
            }
            var promptFieldList = new List<string>();
            if (
                rulesObj.TryGetProperty("promptFields", out var pfProp)
                && pfProp.ValueKind == JsonValueKind.Array
            )
            {
                foreach (var f in pfProp.EnumerateArray())
                {
                    if (
                        f.ValueKind == JsonValueKind.String
                        && !string.IsNullOrWhiteSpace(f.GetString())
                    )
                        promptFieldList.Add(f.GetString()!.Trim());
                }
            }
            if (
                rulesObj.TryGetProperty("requiredFieldKeys", out var rfkProp)
                && rfkProp.ValueKind == JsonValueKind.Array
            )
            {
                foreach (var f in rfkProp.EnumerateArray())
                {
                    if (
                        f.ValueKind == JsonValueKind.String
                        && !string.IsNullOrWhiteSpace(f.GetString())
                    )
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
                        new Dictionary<string, string>
                        {
                            ["fields"] = string.Join(",", promptFieldList),
                        }
                    )
                );
            }
            var requirePositiveAmount =
                rulesObj.TryGetProperty("requireEstimatedAmountPositive", out var reapProp)
                && reapProp.ValueKind == JsonValueKind.True;
            var requireCloseDate =
                rulesObj.TryGetProperty("requireTargetCloseDate", out var rtcdProp)
                && rtcdProp.ValueKind == JsonValueKind.True;
            if (requirePositiveAmount || requireCloseDate)
            {
                ruleSpecs.Add(
                    new WorkflowRuleSpec(
                        "ValidateDetails",
                        "validate.financial_forecast",
                        new Dictionary<string, string>
                        {
                            ["requireEstimatedAmount"] = requirePositiveAmount ? "true" : "false",
                            ["requireTargetCloseDate"] = requireCloseDate ? "true" : "false",
                        }
                    )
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
                        parms ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        if (!parms.ContainsKey(directKey))
                        {
                            parms[directKey] = ExtractJsonPropertyValue(directKey, directProp);
                        }
                    }
                }

                NormalizeRuleParamAliases(parms);
                CollectReferencedPermissions(parms, referencedPermissions);

                ruleSpecs.Add(new WorkflowRuleSpec(cat, rtk.Trim(), parms));
            }
        }

        return ruleSpecs;
    }
}
