using System.Text.Json;
using Core.Application.Abstractions;
using CRM.Application.DTOs.Workflows;

namespace CRM.Application.Services;

/// <summary>
/// Server-authoritative resolver for CRM pipeline workflow roles (<c>pipe_role:*</c>),
/// HRMS/OrganizationCore organizational principals (<c>owner_manager</c>, <c>team_lead</c>),
/// approval authority validation (anti-spoofing + monetary threshold enforcement), and
/// payload-bound <see cref="Domain.Entities.CrmApprovalDecision"/> verification.
/// </summary>
public static partial class CrmWorkflowPrincipalResolver
{
    public static IReadOnlyList<CrmWorkflowRoleDefinition> ParseConfiguredRoles(
        string? customFieldsConfigJson,
        IIdEncryptionService? idEncryption = null
    )
    {
        if (string.IsNullOrWhiteSpace(customFieldsConfigJson))
        {
            return Array.Empty<CrmWorkflowRoleDefinition>();
        }

        try
        {
            using var doc = JsonDocument.Parse(customFieldsConfigJson);
            if (
                doc.RootElement.ValueKind != JsonValueKind.Object
                || !doc.RootElement.TryGetProperty("crmRoles", out var rolesEl)
                || rolesEl.ValueKind != JsonValueKind.Array
            )
            {
                return Array.Empty<CrmWorkflowRoleDefinition>();
            }

            var list = new List<CrmWorkflowRoleDefinition>();
            foreach (var item in rolesEl.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var key = TryGetString(item, "key");
                if (string.IsNullOrWhiteSpace(key))
                {
                    continue;
                }

                var permissions = ReadStringArray(item, "permissions");
                var memberNames = ReadStringArray(item, "memberNames");
                var identityRoleCodes = ReadStringArray(item, "identityRoleCodes");
                var memberUserIds = new List<Guid>();
                foreach (var rawId in ReadStringArray(item, "memberUserIds"))
                {
                    var resolved = TryResolveGuid(rawId, idEncryption);
                    if (resolved.HasValue)
                    {
                        memberUserIds.Add(resolved.Value);
                    }
                }

                decimal? maxThreshold = null;
                if (
                    item.TryGetProperty("maxApprovalThresholdAmount", out var maxEl)
                    && maxEl.ValueKind == JsonValueKind.Number
                    && maxEl.TryGetDecimal(out var decVal)
                    && decVal > 0
                )
                {
                    maxThreshold = decVal;
                }

                list.Add(
                    new CrmWorkflowRoleDefinition(
                        Key: key.Trim(),
                        NameEn: TryGetString(item, "nameEn") ?? key.Trim(),
                        NameAr: TryGetString(item, "nameAr") ?? key.Trim(),
                        Permissions: permissions,
                        MemberNames: memberNames,
                        MemberUserIds: memberUserIds,
                        IdentityRoleCodes: identityRoleCodes,
                        MaxApprovalThresholdAmount: maxThreshold,
                        BackupRoleKey: TryGetString(item, "backupRoleKey")
                    )
                );
            }

            return list;
        }
        catch (JsonException)
        {
            return Array.Empty<CrmWorkflowRoleDefinition>();
        }
    }

    public static HashSet<string> ResolveCallerWorkflowRoles(
        ICurrentUser currentUser,
        IReadOnlyList<CrmWorkflowRoleDefinition> configuredRoles,
        IIdEncryptionService? idEncryption = null
    )
    {
        var roles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (currentUser.Roles is not null)
        {
            foreach (var r in currentUser.Roles)
            {
                if (!string.IsNullOrWhiteSpace(r))
                {
                    roles.Add(r.Trim());
                }
            }
        }

        if (configuredRoles.Count == 0)
        {
            return roles;
        }

        var callerId = currentUser.Id;
        var callerIdentifiers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        AddIdentifier(callerIdentifiers, currentUser.Username);
        AddIdentifier(callerIdentifiers, currentUser.GetClaim("email"));
        AddIdentifier(callerIdentifiers, currentUser.GetClaim("name"));
        AddIdentifier(callerIdentifiers, currentUser.GetClaim("full_name"));

        foreach (var def in configuredRoles)
        {
            if (
                DoesCallerMatchRole(
                    def,
                    currentUser,
                    callerId,
                    callerIdentifiers,
                    roles,
                    idEncryption
                )
            )
            {
                roles.Add(def.Key);
            }
        }

        return roles;
    }

    private static bool DoesCallerMatchRole(
        CrmWorkflowRoleDefinition def,
        ICurrentUser currentUser,
        Guid? callerId,
        HashSet<string> callerIdentifiers,
        HashSet<string> identityRoles,
        IIdEncryptionService? idEncryption
    )
    {
        if (identityRoles.Contains(def.Key))
        {
            return true;
        }

        var hasExplicitMembershipConfig =
            def.MemberUserIds.Count > 0
            || def.MemberNames.Count > 0
            || def.IdentityRoleCodes.Count > 0;

        if (hasExplicitMembershipConfig)
        {
            if (callerId.HasValue && def.MemberUserIds.Contains(callerId.Value))
            {
                return true;
            }

            if (def.IdentityRoleCodes.Any(identityRoles.Contains))
            {
                return true;
            }

            foreach (var entry in def.MemberNames)
            {
                if (identityRoles.Contains(entry) || callerIdentifiers.Contains(entry))
                {
                    return true;
                }

                if (callerId.HasValue)
                {
                    var resolved = TryResolveGuid(entry, idEncryption);
                    if (resolved.HasValue && resolved.Value == callerId.Value)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        // Unassigned queue fallback: match callers holding all required permissions of this workflow role.
        return def.Permissions.Count > 0
            && def.Permissions.All(p => currentUser.HasPermission(p));
    }

    private static void AddIdentifier(HashSet<string> set, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            set.Add(value.Trim());
        }
    }

    private static string? TryGetString(JsonElement element, string propName) =>
        element.TryGetProperty(propName, out var val) && val.ValueKind == JsonValueKind.String
            ? val.GetString()
            : null;

    private static IReadOnlyList<string> ReadStringArray(JsonElement element, string propName)
    {
        if (
            !element.TryGetProperty(propName, out var arr)
            || arr.ValueKind != JsonValueKind.Array
        )
        {
            return Array.Empty<string>();
        }

        var result = new List<string>();
        foreach (var item in arr.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String)
            {
                var s = item.GetString()?.Trim();
                if (!string.IsNullOrWhiteSpace(s))
                {
                    result.Add(s);
                }
            }
        }

        return result;
    }

    private static Guid? TryResolveGuid(string? raw, IIdEncryptionService? idEncryption)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var trimmed = raw.Trim();
        if (Guid.TryParse(trimmed, out var parsed) && parsed != Guid.Empty)
        {
            return parsed;
        }

        var decrypted = idEncryption?.TryDecrypt(trimmed);
        return decrypted.HasValue && decrypted.Value != Guid.Empty ? decrypted.Value : null;
    }
}
