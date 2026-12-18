using System.Text.Json;
using System.Text.RegularExpressions;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Services;

/// <summary>
/// Pure application-layer validation and context-scoped read resolution for
/// <c>AdminPreference.RecordDisplayPreferencesJson</c> (S05 Amendment A).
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
