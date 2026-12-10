using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Services;

internal static partial class RolePermissionAssignmentValidator
{
    private static async Task<Error?> ValidateRequiredCustomFieldsAsync(
        IReadOnlyList<(
            Guid PermissionId,
            string? Scope,
            List<string>? Restrictions,
            string? RecordScope
        )> validAssignments,
        IReadOnlyDictionary<Guid, Permission> permissionsById,
        ICustomFieldRequiredFieldsQuery requiredFields,
        ILocalizer localizer,
        CancellationToken ct
    )
    {
        var resourcesWithRestrictions = validAssignments
            .Where(a => a.Restrictions is { Count: > 0 })
            .Select(a => permissionsById[a.PermissionId].Resource)
            .Distinct(StringComparer.OrdinalIgnoreCase);

        foreach (var resource in resourcesWithRestrictions)
        {
            var requiredKeys = await requiredFields.GetRequiredFieldKeysAsync(resource, ct)
                ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var (permissionId, _, restrictions, _) in validAssignments)
            {
                if (
                    restrictions is not { Count: > 0 }
                    || !string.Equals(
                        permissionsById[permissionId].Resource,
                        resource,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    continue;
                }

                var conflicting = restrictions.Where(requiredKeys.Contains).ToList();
                if (conflicting.Count > 0)
                {
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        localizer[
                            "fieldRestriction.requiredFieldCannotBeRestricted",
                            new { field = string.Join(", ", conflicting) }
                        ]
                    );
                }
            }
        }

        return null;
    }

    internal static List<RolePermission> BuildRolePermissionEntities(
        Guid roleId,
        IReadOnlyList<(
            Guid PermissionId,
            string? Scope,
            List<string>? Restrictions,
            string? RecordScope
        )> validAssignments
    )
    {
        var entities = new List<RolePermission>(validAssignments.Count);
        foreach (var (permId, scope, restrictions, recordScope) in validAssignments)
        {
            var normalized = NormalizeRestrictedFields(restrictions);
            entities.Add(
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    RoleId = roleId,
                    PermissionId = permId,
                    ScopeOverride = scope,
                    RecordScope = string.IsNullOrWhiteSpace(recordScope)
                        ? null
                        : recordScope.Trim().ToLowerInvariant(),
                    RestrictedFieldsJson = normalized is { Count: > 0 }
                        ? JsonSerializer.Serialize(normalized)
                        : null,
                }
            );
        }

        return entities;
    }

    internal static List<Guid> FindModifiedPermissionIds(
        IReadOnlyDictionary<Guid, (string? Scope, string? RestrictionsJson, string? RecordScope)> previousSnapshot,
        IReadOnlyList<RolePermission> newRolePermissions
    ) =>
        newRolePermissions
            .Where(rp =>
                previousSnapshot.TryGetValue(rp.PermissionId, out var prev)
                && (
                    !string.Equals(
                        prev.Scope,
                        string.IsNullOrWhiteSpace(rp.ScopeOverride)
                            ? null
                            : rp.ScopeOverride.Trim(),
                        StringComparison.OrdinalIgnoreCase
                    )
                    || !string.Equals(
                        prev.RecordScope,
                        string.IsNullOrWhiteSpace(rp.RecordScope)
                            ? null
                            : rp.RecordScope.Trim(),
                        StringComparison.OrdinalIgnoreCase
                    )
                    || !string.Equals(
                        prev.RestrictionsJson,
                        NormalizeSerializedRestrictions(rp.RestrictedFieldsJson),
                        StringComparison.Ordinal
                    )
                )
            )
            .Select(rp => rp.PermissionId)
            .ToList();

    internal static List<string>? NormalizeRestrictedFields(IEnumerable<string>? fields)
    {
        if (fields is null)
            return null;

        var normalized = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var field in fields)
        {
            if (string.IsNullOrWhiteSpace(field))
                continue;

            var trimmed = field.Trim();
            if (seen.Add(trimmed))
            {
                normalized.Add(trimmed);
            }
        }

        return normalized.Count > 0 ? normalized : null;
    }

    internal static string? NormalizeSerializedRestrictions(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            var parsed = JsonSerializer.Deserialize<List<string>>(json);
            var normalized = NormalizeRestrictedFields(parsed);
            return normalized is { Count: > 0 } ? JsonSerializer.Serialize(normalized) : null;
        }
        catch (JsonException)
        {
            return json.Trim();
        }
    }

    private static bool TryResolveGuid(
        string? rawId,
        IIdEncryptionService idEncryption,
        out Guid parsedId
    )
    {
        parsedId = Guid.Empty;
        if (string.IsNullOrWhiteSpace(rawId))
            return false;

        if (Guid.TryParse(rawId.Trim(), out var direct) && direct != Guid.Empty)
        {
            parsedId = direct;
            return true;
        }

        var decrypted = idEncryption.TryDecrypt(rawId.Trim());
        if (decrypted.HasValue && decrypted.Value != Guid.Empty)
        {
            parsedId = decrypted.Value;
            return true;
        }

        return false;
    }
}
