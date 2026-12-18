using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Services;

/// <summary>
/// Pure application-layer validation, context-scoped resolution, LRU eviction, and UTF-8 byte-budget
/// serialization for <c>AdminPreference.RecordDisplayPreferencesJson</c> (S05 Amendment A).
/// </summary>
public static partial class RecordDisplayPreferencesHelper
{
    /// <summary>Maximum number of tenant/platform operating contexts retained per administrator.</summary>
    public const int MaxContextEntries = 50;

    /// <summary>Maximum number of per-registry overrides permitted within a single operating context.</summary>
    public const int MaxRegistryOverridesPerContext = 100;

    /// <summary>Maximum serialized UTF-8 byte size for <c>RecordDisplayPreferencesJson</c>.</summary>
    public const int MaxUtf8Bytes = 4000;

    /// <summary>Canonical default mode when no explicit preference is configured.</summary>
    public const string DefaultMode = "adaptive";

    /// <summary>Sentinel value allowing a registry override patch to clear a single mode back to global inheritance.</summary>
    public const string InheritToken = "inherit";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static readonly HashSet<string> AllowedViewModes = new(StringComparer.OrdinalIgnoreCase)
    {
        "adaptive",
        "full_page",
        "side_sheet",
        "split_view",
        "expanded_row",
    };

    private static readonly HashSet<string> AllowedEditModes = new(StringComparer.OrdinalIgnoreCase)
    {
        "adaptive",
        "full_page",
        "side_sheet",
        "dialog",
    };

    [GeneratedRegex("^[a-z0-9][a-z0-9._-]{1,63}$", RegexOptions.CultureInvariant)]
    private static partial Regex RegistryKeyPattern();

    /// <summary>Returns true when <paramref name="value"/> is a supported record View presentation mode.</summary>
    public static bool IsValidViewMode(string? value) =>
        !string.IsNullOrWhiteSpace(value) && AllowedViewModes.Contains(value.Trim());

    /// <summary>Returns true when <paramref name="value"/> is a supported record View mode or "inherit".</summary>
    public static bool IsValidRegistryViewMode(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && (
            AllowedViewModes.Contains(value.Trim())
            || string.Equals(value.Trim(), InheritToken, StringComparison.OrdinalIgnoreCase)
        );

    /// <summary>Returns true when <paramref name="value"/> is a supported record Edit presentation mode.</summary>
    public static bool IsValidEditMode(string? value) =>
        !string.IsNullOrWhiteSpace(value) && AllowedEditModes.Contains(value.Trim());

    /// <summary>Returns true when <paramref name="value"/> is a supported record Edit mode or "inherit".</summary>
    public static bool IsValidRegistryEditMode(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && (
            AllowedEditModes.Contains(value.Trim())
            || string.Equals(value.Trim(), InheritToken, StringComparison.OrdinalIgnoreCase)
        );

    /// <summary>Returns true when <paramref name="value"/> matches the canonical registry key format.</summary>
    public static bool IsValidRegistryKey(string? value) =>
        !string.IsNullOrWhiteSpace(value) && RegistryKeyPattern().IsMatch(value.Trim());

    /// <summary>Returns an empty default record display DTO with zero side effects.</summary>
    public static AccountRecordDisplayPreferencesDto CreateDefault() =>
        new(
            new RecordDisplayGlobalPreferenceDto(DefaultMode, DefaultMode),
            new Dictionary<string, RecordDisplayRegistryOverrideDto>(StringComparer.Ordinal)
        );

    /// <summary>
    /// Reads effective S05 record presentation preferences for <paramref name="contextKey"/> with zero database writes.
    /// </summary>
    public static AccountRecordDisplayPreferencesDto GetForContext(
        string? existingJson,
        string contextKey
    )
    {
        var map = ParseContexts(existingJson);
        if (!map.TryGetValue(contextKey, out var entry))
            return CreateDefault();

        var viewMode = IsValidViewMode(entry.GlobalViewMode)
            ? entry.GlobalViewMode!.Trim().ToLowerInvariant()
            : DefaultMode;
        var editMode = IsValidEditMode(entry.GlobalEditMode)
            ? entry.GlobalEditMode!.Trim().ToLowerInvariant()
            : DefaultMode;

        var registries = new Dictionary<string, RecordDisplayRegistryOverrideDto>(
            StringComparer.Ordinal
        );
        if (entry.Registries is not null)
        {
            foreach (var (key, ov) in entry.Registries)
            {
                if (!IsValidRegistryKey(key) || ov is null)
                    continue;

                var regView = IsValidViewMode(ov.ViewMode)
                    ? ov.ViewMode!.Trim().ToLowerInvariant()
                    : null;
                var regEdit = IsValidEditMode(ov.EditMode)
                    ? ov.EditMode!.Trim().ToLowerInvariant()
                    : null;

                if (regView is not null || regEdit is not null)
                {
                    registries[key.Trim().ToLowerInvariant()] =
                        new RecordDisplayRegistryOverrideDto(regView, regEdit);
                }
            }
        }

        return new AccountRecordDisplayPreferencesDto(
            new RecordDisplayGlobalPreferenceDto(viewMode, editMode),
            registries
        );
    }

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

    private static Dictionary<string, StoredContextEntry> ParseContexts(string? json)
    {
        var result = new Dictionary<string, StoredContextEntry>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(json))
            return result;

        try
        {
            var parsed = JsonSerializer.Deserialize<Dictionary<string, StoredContextEntry>>(
                json,
                JsonOptions
            );
            if (parsed is null)
                return result;

            foreach (var (key, value) in parsed)
            {
                if (!string.IsNullOrWhiteSpace(key) && value is not null)
                    result[key.Trim()] = value;
            }
        }
        catch (JsonException)
        {
            return new Dictionary<string, StoredContextEntry>(StringComparer.OrdinalIgnoreCase);
        }

        return result;
    }

    private sealed record StoredContextEntry(
        string? GlobalViewMode,
        string? GlobalEditMode,
        Dictionary<string, StoredRegistryOverride>? Registries,
        DateTime UpdatedAtUtc
    );

    private sealed record StoredRegistryOverride(string? ViewMode, string? EditMode);
}
