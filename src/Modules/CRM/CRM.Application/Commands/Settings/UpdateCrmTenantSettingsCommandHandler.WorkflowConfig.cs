using Core.Application.Common;

namespace CRM.Application.Commands.Settings;

/// <summary>
/// Custom fields and workflow-role protection helpers for <see cref="UpdateCrmTenantSettingsCommandHandler"/>.
/// </summary>
public sealed partial class UpdateCrmTenantSettingsCommandHandler
{
    private static Result<(
        string Json,
        bool CrmRolesPreserved
    )> ResolveAndProtectCustomFieldsConfigJson(string? currentJson, string incomingJson)
    {
        try
        {
            var node = System.Text.Json.Nodes.JsonNode.Parse(incomingJson);
            if (node is not System.Text.Json.Nodes.JsonObject incomingObj)
            {
                return Error.Validation(
                    "CRM_VALIDATION_FAILED",
                    "CustomFieldsConfigJson must be a valid JSON object."
                );
            }

            if (!incomingObj.ContainsKey("crmRoles"))
            {
                if (TryExtractCrmRolesNode(currentJson, out var currentRolesNode))
                {
                    incomingObj["crmRoles"] = currentRolesNode?.DeepClone();
                    return (incomingObj.ToJsonString(), CrmRolesPreserved: true);
                }

                return (incomingJson, CrmRolesPreserved: true);
            }

            return (incomingJson, CrmRolesPreserved: false);
        }
        catch (System.Text.Json.JsonException)
        {
            return Error.Validation(
                "CRM_VALIDATION_FAILED",
                "CustomFieldsConfigJson must be valid JSON."
            );
        }
    }

    private static bool HasCrmRolesChanged(string? currentJson, string incomingJson)
    {
        if (!TryExtractCrmRolesNode(incomingJson, out var incomingRoles))
        {
            return false;
        }

        if (!TryExtractCrmRolesNode(currentJson, out var currentRoles))
        {
            return true;
        }

        return !System.Text.Json.Nodes.JsonNode.DeepEquals(currentRoles, incomingRoles);
    }

    private static bool TryExtractCrmRolesNode(
        string? json,
        out System.Text.Json.Nodes.JsonNode? rolesNode
    )
    {
        rolesNode = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            if (
                System.Text.Json.Nodes.JsonNode.Parse(json)
                    is System.Text.Json.Nodes.JsonObject root
                && root.TryGetPropertyValue("crmRoles", out var value)
            )
            {
                rolesNode = value;
                return true;
            }
        }
        catch (System.Text.Json.JsonException)
        {
            // Ignore malformed JSON
        }

        return false;
    }
}
