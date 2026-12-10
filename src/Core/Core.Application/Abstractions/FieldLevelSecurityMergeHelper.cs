using System.Collections.Frozen;
using System.Text.Json;

namespace Core.Application.Abstractions;

/// <summary>
/// Single permission grant input for computing effective field-level security restrictions.
/// </summary>
public readonly record struct RoleFieldRestrictionGrant(
    Guid RoleId,
    string Resource,
    string Action,
    string? RestrictedFieldsJson
);

/// <summary>
/// Shared multi-role FLS intersection and additive <c>UserGroupRestriction</c> union calculator.
/// Used identically across token generation, standing <c>TenantMembership</c> resolution, and unit tests.
/// </summary>
public static class FieldLevelSecurityMergeHelper
{
    private static readonly FrozenSet<string> ReadCapableActions = new HashSet<string>(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "view",
        "read",
        "list",
        "export",
        "view_details",
        "view-history",
        "view-usage",
        "view_analytics",
        "view_health",
        "view-sensitive",
        "audit",
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="action"/> represents a read/view/export capability
    /// rather than an isolated write/delete-only grant.
    /// </summary>
    public static bool IsReadCapableAction(string? action)
    {
        if (string.IsNullOrWhiteSpace(action))
        {
            return false;
        }

        var trimmed = action.Trim();
        return ReadCapableActions.Contains(trimmed)
            || trimmed.StartsWith("view", StringComparison.OrdinalIgnoreCase)
            || trimmed.StartsWith("export", StringComparison.OrdinalIgnoreCase)
            || trimmed.EndsWith("_view", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Computes effective restricted fields per resource:
    /// 1. Within each role for a given resource, unions all restricted fields configured across that role's grants.
    /// 2. Across active roles holding that resource (preferring roles with a read-capable permission when present),
    ///    takes the INTERSECTION so a broader role unrestricts what it permits without stripping another resource's restrictions.
    /// 3. Unions explicit <paramref name="groupRestrictions"/> on top as non-overridable security caps.
    /// </summary>
    public static Dictionary<string, List<string>> ComputeEffectiveRestrictedFields(
        IEnumerable<RoleFieldRestrictionGrant> roleGrants,
        IEnumerable<KeyValuePair<string, string>>? groupRestrictions = null,
        IReadOnlyDictionary<string, string>? permissionCodeToResource = null,
        IReadOnlySet<string>? knownResources = null
    )
    {
        var byResource = new Dictionary<string, List<RoleFieldRestrictionGrant>>(
            StringComparer.OrdinalIgnoreCase
        );

        foreach (var grant in roleGrants)
        {
            if (string.IsNullOrWhiteSpace(grant.Resource))
            {
                continue;
            }

            var resource = grant.Resource.Trim().ToLowerInvariant();
            if (!byResource.TryGetValue(resource, out var list))
            {
                list = [];
                byResource[resource] = list;
            }

            list.Add(grant);
        }

        var result = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var (resource, grants) in byResource)
        {
            var perRoleUnions = new Dictionary<Guid, HashSet<string>>();
            var readCapableRoles = new HashSet<Guid>();
            var writeCapableRoles = new HashSet<Guid>();

            foreach (var grant in grants)
            {
                if (!perRoleUnions.TryGetValue(grant.RoleId, out var roleFields))
                {
                    roleFields = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    perRoleUnions[grant.RoleId] = roleFields;
                }

                if (IsReadCapableAction(grant.Action))
                {
                    readCapableRoles.Add(grant.RoleId);
                }
                else
                {
                    writeCapableRoles.Add(grant.RoleId);
                }

                foreach (var field in ParseRestrictedFields(grant.RestrictedFieldsJson))
                {
                    roleFields.Add(field);
                }
            }

            static HashSet<string> IntersectRoleSet(
                IEnumerable<Guid> roleIds,
                IReadOnlyDictionary<Guid, HashSet<string>> unions
            )
            {
                HashSet<string>? intersection = null;
                foreach (var roleId in roleIds)
                {
                    var roleFields = unions[roleId];
                    if (intersection is null)
                    {
                        intersection = new HashSet<string>(
                            roleFields,
                            StringComparer.OrdinalIgnoreCase
                        );
                    }
                    else
                    {
                        intersection.IntersectWith(roleFields);
                    }

                    if (intersection.Count == 0)
                    {
                        break;
                    }
                }

                return intersection ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            }

            var effective =
                readCapableRoles.Count > 0
                    ? IntersectRoleSet(readCapableRoles, perRoleUnions)
                    : IntersectRoleSet(perRoleUnions.Keys, perRoleUnions);

            if (readCapableRoles.Count > 0 && writeCapableRoles.Count > 0)
            {
                // A read-only role with empty restrictions must not strip field locks carried by all write-capable roles.
                effective.UnionWith(IntersectRoleSet(writeCapableRoles, perRoleUnions));
            }

            if (effective.Count > 0)
            {
                result[resource] = effective.ToList();
            }
        }

        if (groupRestrictions is not null)
        {
            foreach (var (permissionCode, restrictedFieldsJson) in groupRestrictions)
            {
                var key = PermissionResourceNormalizer.ExtractResource(
                    permissionCode,
                    permissionCodeToResource,
                    knownResources
                );
                if (string.IsNullOrEmpty(key))
                {
                    continue;
                }

                var fields = ParseRestrictedFields(restrictedFieldsJson)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                if (fields.Count == 0)
                {
                    continue;
                }

                if (result.TryGetValue(key, out var existing))
                {
                    result[key] = existing.Union(fields, StringComparer.OrdinalIgnoreCase).ToList();
                }
                else
                {
                    result[key] = fields;
                }
            }
        }

        return result;
    }

    /// <summary>
    /// Deserializes a JSON array of restricted field names into trimmed non-empty strings.
    /// </summary>
    public static IEnumerable<string> ParseRestrictedFields(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            var list = JsonSerializer.Deserialize<List<string>>(json);
            if (list is null || list.Count == 0)
            {
                return [];
            }

            return list.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim());
        }
        catch
        {
            return [];
        }
    }
}
