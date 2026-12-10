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
                var memberUserIds = ParseGuidArray(item, idEncryption, "memberUserIds");
                var memberTeamIds = ParseGuidArray(item, idEncryption, "memberTeamIds", "teamIds");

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
                        BackupRoleKey: TryGetString(item, "backupRoleKey"),
                        MemberTeamIds: memberTeamIds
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
        IIdEncryptionService? idEncryption = null,
        IReadOnlyCollection<Guid>? callerTeamIds = null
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
        // Only match immutable login username for legacy MemberNames configs; never trust mutable JWT email/name/full_name claims.
        AddIdentifier(callerIdentifiers, currentUser.Username);

        foreach (var def in configuredRoles)
        {
            if (
                DoesCallerMatchRole(
                    def,
                    currentUser,
                    callerId,
                    callerIdentifiers,
                    callerTeamIds,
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
        IReadOnlyCollection<Guid>? callerTeamIds,
        HashSet<string> identityRoles,
        IIdEncryptionService? idEncryption
    )
    {
        if (identityRoles.Contains(def.Key))
        {
            return true;
        }

        var hasMemberTeamIds = def.MemberTeamIds is { Count: > 0 };
        var hasExplicitMembershipConfig =
            def.MemberUserIds.Count > 0
            || hasMemberTeamIds
            || def.MemberNames.Count > 0
            || def.IdentityRoleCodes.Count > 0;

        if (hasExplicitMembershipConfig)
        {
            if (callerId.HasValue && def.MemberUserIds.Contains(callerId.Value))
            {
                return true;
            }

            if (
                hasMemberTeamIds
                && callerTeamIds is { Count: > 0 }
                && def.MemberTeamIds!.Any(callerTeamIds.Contains)
            )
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

        // Fail closed on empty pipe_role:* queues instead of granting everyone with generic permissions.
        if (def.Key.StartsWith("pipe_role:", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return def.Permissions.Count > 0 && def.Permissions.All(p => currentUser.HasPermission(p));
    }

    private static IReadOnlyList<Guid> ParseGuidArray(
        JsonElement item,
        IIdEncryptionService? idEncryption,
        params string[] propertyNames
    )
    {
        var result = new List<Guid>();
        foreach (var propName in propertyNames)
        {
            foreach (var rawId in ReadStringArray(item, propName))
            {
                var resolved = TryResolveGuid(rawId, idEncryption);
                if (resolved.HasValue && !result.Contains(resolved.Value))
                {
                    result.Add(resolved.Value);
                }
            }
        }

        return result;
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
        if (!element.TryGetProperty(propName, out var arr) || arr.ValueKind != JsonValueKind.Array)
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
