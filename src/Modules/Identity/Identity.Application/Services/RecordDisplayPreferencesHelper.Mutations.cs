using System.Text;
using System.Text.Json;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Services;

/// <summary>
/// Context-scoped mutation, LRU eviction, and UTF-8 byte-budget serialization helpers for
/// <see cref="RecordDisplayPreferencesHelper"/>.
/// </summary>
public static partial class RecordDisplayPreferencesHelper
{
    /// <summary>
    /// Replaces record display preferences for <paramref name="contextKey"/> only (preserving all sibling contexts).
    /// </summary>
    public static string? ApplyFullContextUpdate(
        string? existingJson,
        string contextKey,
        AccountRecordDisplayPreferencesDto incoming,
        out bool exceedsByteLimit
    )
    {
        var map = ParseContexts(existingJson);
        var globalView = IsValidViewMode(incoming.Global?.ViewMode)
            ? incoming.Global!.ViewMode.Trim().ToLowerInvariant()
            : DefaultMode;
        var globalEdit = IsValidEditMode(incoming.Global?.EditMode)
            ? incoming.Global!.EditMode.Trim().ToLowerInvariant()
            : DefaultMode;

        var registries = new Dictionary<string, StoredRegistryOverride>(StringComparer.Ordinal);
        if (incoming.Registries is not null)
        {
            foreach (var (rawKey, ov) in incoming.Registries)
            {
                if (!IsValidRegistryKey(rawKey) || ov is null)
                    continue;

                var view = NormalizeOptionalMode(ov.ViewMode, IsValidViewMode);
                var edit = NormalizeOptionalMode(ov.EditMode, IsValidEditMode);
                if (view is not null || edit is not null)
                {
                    registries[rawKey.Trim().ToLowerInvariant()] = new StoredRegistryOverride(
                        view,
                        edit
                    );
                }
            }
        }

        UpdateContextEntry(map, contextKey, globalView, globalEdit, registries);
        return SerializeBounded(map, out exceedsByteLimit);
    }

    /// <summary>
    /// Atomically patches global defaults or a single registry override for <paramref name="contextKey"/>
    /// without mutating unrelated scopes, sibling registries, or other tenants' preferences.
    /// </summary>
    public static string? ApplyAtomicPatch(
        string? existingJson,
        string contextKey,
        PatchAccountRecordDisplayPreferencesRequest patch,
        out bool exceedsByteLimit,
        out bool exceedsRegistryCap
    )
    {
        exceedsRegistryCap = false;
        var map = ParseContexts(existingJson);
        var current = GetForContext(existingJson, contextKey);

        var globalView = current.Global.ViewMode;
        var globalEdit = current.Global.EditMode;
        var registries = new Dictionary<string, StoredRegistryOverride>(StringComparer.Ordinal);
        foreach (var (key, ov) in current.Registries)
            registries[key] = new StoredRegistryOverride(ov.ViewMode, ov.EditMode);

        if (patch.ResetGlobal)
        {
            globalView = DefaultMode;
            globalEdit = DefaultMode;
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(patch.GlobalViewMode))
                globalView = patch.GlobalViewMode.Trim().ToLowerInvariant();
            if (!string.IsNullOrWhiteSpace(patch.GlobalEditMode))
                globalEdit = patch.GlobalEditMode.Trim().ToLowerInvariant();
        }

        if (!string.IsNullOrWhiteSpace(patch.RegistryKey))
        {
            var normalizedKey = patch.RegistryKey.Trim().ToLowerInvariant();
            if (patch.ResetRegistryOverride)
            {
                registries.Remove(normalizedKey);
            }
            else
            {
                registries.TryGetValue(normalizedKey, out var existingOv);
                var nextView = patch.RegistryViewMode is not null
                    ? NormalizeOptionalMode(patch.RegistryViewMode, IsValidViewMode)
                    : existingOv?.ViewMode;
                var nextEdit = patch.RegistryEditMode is not null
                    ? NormalizeOptionalMode(patch.RegistryEditMode, IsValidEditMode)
                    : existingOv?.EditMode;

                if (nextView is null && nextEdit is null)
                {
                    registries.Remove(normalizedKey);
                }
                else
                {
                    if (
                        !registries.ContainsKey(normalizedKey)
                        && registries.Count >= MaxRegistryOverridesPerContext
                    )
                    {
                        exceedsRegistryCap = true;
                        exceedsByteLimit = false;
                        return existingJson;
                    }

                    registries[normalizedKey] = new StoredRegistryOverride(nextView, nextEdit);
                }
            }
        }

        UpdateContextEntry(map, contextKey, globalView, globalEdit, registries);
        return SerializeBounded(map, out exceedsByteLimit);
    }

    private static string? NormalizeOptionalMode(string? raw, Func<string?, bool> validator)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        var trimmed = raw.Trim();
        if (string.Equals(trimmed, InheritToken, StringComparison.OrdinalIgnoreCase))
            return null;

        return validator(trimmed) ? trimmed.ToLowerInvariant() : null;
    }

    private static void UpdateContextEntry(
        Dictionary<string, StoredContextEntry> map,
        string contextKey,
        string globalView,
        string globalEdit,
        Dictionary<string, StoredRegistryOverride> registries
    )
    {
        var isDefaultGlobal =
            string.Equals(globalView, DefaultMode, StringComparison.Ordinal)
            && string.Equals(globalEdit, DefaultMode, StringComparison.Ordinal);

        if (isDefaultGlobal && registries.Count == 0)
        {
            map.Remove(contextKey);
            return;
        }

        map[contextKey] = new StoredContextEntry(
            globalView,
            globalEdit,
            registries,
            DateTime.UtcNow
        );
    }

    private static string? SerializeBounded(
        Dictionary<string, StoredContextEntry> map,
        out bool exceedsByteLimit
    )
    {
        while (map.Count > MaxContextEntries)
        {
            var oldestKey = map.OrderBy(kvp => kvp.Value.UpdatedAtUtc)
                .ThenBy(kvp => kvp.Key, StringComparer.Ordinal)
                .First()
                .Key;
            map.Remove(oldestKey);
        }

        if (map.Count == 0)
        {
            exceedsByteLimit = false;
            return null;
        }

        var serialized = JsonSerializer.Serialize(map, JsonOptions);
        exceedsByteLimit = Encoding.UTF8.GetByteCount(serialized) > MaxUtf8Bytes;
        return serialized;
    }
}
