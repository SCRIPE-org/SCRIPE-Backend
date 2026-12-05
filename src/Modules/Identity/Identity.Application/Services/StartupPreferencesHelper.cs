using System.Text;
using System.Text.Json;
using Core.Application.Abstractions;
using Identity.Application.DTOs.Account;

namespace Identity.Application.Services;

/// <summary>
/// Server-side context resolution, LRU eviction, and UTF-8 byte-budget helpers for <c>AdminPreference.StartupPreferencesJson</c>.
/// </summary>
internal static class StartupPreferencesHelper
{
    public const int MaxContextEntries = 50;
    public const int MaxUtf8Bytes = 4000;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Resolves the canonical context key (<c>{tenantGuid}</c> or <c>platform</c>) strictly from server-verified claims.
    /// </summary>
    public static string ResolveContextKey(ICurrentUser currentUser)
    {
        var effectiveTenantId = currentUser.ContextTenantId
            ?? currentUser.ClaimTenantId
            ?? currentUser.TenantId;
        return effectiveTenantId?.ToString("D") ?? "platform";
    }

    /// <summary>
    /// Parses the serialized <c>StartupPreferencesJson</c> dictionary safely, returning an empty case-insensitive map on invalid/empty input.
    /// </summary>
    public static Dictionary<string, StartupPreferenceEntryDto> ParseEntries(string? json)
    {
        var result = new Dictionary<string, StartupPreferenceEntryDto>(
            StringComparer.OrdinalIgnoreCase
        );

        if (string.IsNullOrWhiteSpace(json))
            return result;

        try
        {
            var raw = JsonSerializer.Deserialize<Dictionary<string, StartupPreferenceEntryDto>>(
                json,
                JsonOptions
            );
            if (raw is null)
                return result;

            foreach (var (key, entry) in raw)
            {
                if (
                    !string.IsNullOrWhiteSpace(key)
                    && entry is not null
                    && !string.IsNullOrWhiteSpace(entry.Target)
                )
                {
                    result[key.Trim()] = entry;
                }
            }
        }
        catch (JsonException)
        {
            return new Dictionary<string, StartupPreferenceEntryDto>(
                StringComparer.OrdinalIgnoreCase
            );
        }

        return result;
    }

    /// <summary>
    /// Returns the stored startup landing target token for <paramref name="contextKey"/>, or <c>null</c> when none exists.
    /// </summary>
    public static string? GetActiveStartupTarget(string? json, string contextKey)
    {
        var entries = ParseEntries(json);
        return
            entries.TryGetValue(contextKey, out var entry)
            && !string.IsNullOrWhiteSpace(entry.Target)
            ? entry.Target
            : null;
    }

    /// <summary>
    /// Applies an upsert or removal for <paramref name="contextKey"/>, enforces the 50-entry LRU cap,
    /// and validates the serialized UTF-8 payload size against <see cref="MaxUtf8Bytes"/>.
    /// </summary>
    public static string ApplyAndSerialize(
        string? existingJson,
        string contextKey,
        string? normalizedTarget,
        bool clearTarget,
        out bool exceedsByteLimit
    )
    {
        var entries = ParseEntries(existingJson);

        if (
            clearTarget
            || string.IsNullOrWhiteSpace(normalizedTarget)
            || string.Equals(normalizedTarget, "default", StringComparison.OrdinalIgnoreCase)
        )
        {
            entries.Remove(contextKey);
        }
        else
        {
            entries[contextKey] = new StartupPreferenceEntryDto(normalizedTarget, DateTime.UtcNow);
        }

        while (entries.Count > MaxContextEntries)
        {
            var oldestKey = entries
                .OrderBy(kvp => kvp.Value.UpdatedAtUtc)
                .ThenBy(kvp => kvp.Key, StringComparer.Ordinal)
                .First()
                .Key;
            entries.Remove(oldestKey);
        }

        var json = entries.Count == 0 ? "{}" : JsonSerializer.Serialize(entries, JsonOptions);
        exceedsByteLimit = Encoding.UTF8.GetByteCount(json) > MaxUtf8Bytes;
        return json;
    }
}
