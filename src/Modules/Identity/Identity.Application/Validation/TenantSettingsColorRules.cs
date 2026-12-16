using System.Collections.Frozen;
using System.Text.RegularExpressions;

namespace Identity.Application.Validation;

/// <summary>
/// Hex-only write validation and legacy named-token read normalization helpers for tenant and system
/// primary/secondary branding colors.
/// </summary>
internal static partial class TenantSettingsColorRules
{
    private static readonly FrozenDictionary<string, string> LegacyPaletteTokens = new Dictionary<
        string,
        string
    >(StringComparer.OrdinalIgnoreCase)
    {
        ["primary"] = "#3B82F6",
        ["secondary"] = "#0F172A",
        ["default"] = "#3B82F6",
        ["blue"] = "#3B82F6",
        ["indigo"] = "#6366F1",
        ["violet"] = "#8B5CF6",
        ["purple"] = "#9333EA",
        ["emerald"] = "#10B981",
        ["teal"] = "#14B8A6",
        ["lime"] = "#84CC16",
        ["amber"] = "#F59E0B",
        ["orange"] = "#F97316",
        ["rose"] = "#F43F5E",
        ["pink"] = "#EC4899",
        ["cyan"] = "#06B6D4",
        ["fuchsia"] = "#D946EF",
        ["gold"] = "#E5A93C",
        ["slate"] = "#64748B",
        ["zinc"] = "#71717A",
        ["crimson"] = "#DC2626",
        ["navy"] = "#1E3A8A",
        ["green"] = "#16A34A",
    }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Normalizes a persisted branding color value for read responses so legacy named theme tokens
    /// become canonical <c>#RRGGBB</c> hex strings compatible with general settings updates.
    /// </summary>
    internal static string? NormalizeReadableHexColor(string? storedColor)
    {
        if (string.IsNullOrWhiteSpace(storedColor))
        {
            return null;
        }

        var trimmed = storedColor.Trim();
        if (HexColorRegex().IsMatch(trimmed))
        {
            return trimmed;
        }

        return LegacyPaletteTokens.TryGetValue(trimmed, out var mappedHex) ? mappedHex : null;
    }

    [GeneratedRegex(@"\A#[0-9a-fA-F]{6}\z")]
    private static partial Regex HexColorRegex();
}
