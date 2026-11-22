using System.Text;
using System.Text.RegularExpressions;

namespace Identity.Application.Services;

/// <summary>
/// Strict ASCII parser and syntax validator for structured startup landing tokens.
/// Rejects raw routes, external URLs, protocol-relative paths, non-ASCII characters, and tokens over 128 bytes.
/// </summary>
public static partial class LandingTargetParser
{
    /// <summary>Maximum permitted length (ASCII characters / bytes) of a landing target token.</summary>
    public const int MaxTokenLength = 128;

    [GeneratedRegex(
        @"\A(default|overview|hub|workspace:[a-z0-9][a-z0-9-]{0,63}|menu:[a-z0-9][a-z0-9-_]{0,99})\z",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture
    )]
    private static partial Regex TokenRegex();

    /// <summary>
    /// Attempts to parse and normalize a raw landing target string into a <see cref="ParsedLandingTarget"/>.
    /// </summary>
    public static bool TryParse(string? raw, out ParsedLandingTarget parsed)
    {
        parsed = default;
        if (string.IsNullOrWhiteSpace(raw) || raw.Any(char.IsControl))
            return false;

        var trimmed = raw.Trim();
        if (trimmed.Length == 0 || trimmed.Length > MaxTokenLength || !Ascii.IsValid(trimmed))
            return false;

        var normalized = trimmed.ToLowerInvariant();
        if (!TokenRegex().IsMatch(normalized))
            return false;

        if (normalized == "default")
        {
            parsed = new ParsedLandingTarget(LandingTargetKind.Default, null, normalized);
            return true;
        }

        if (normalized == "overview")
        {
            parsed = new ParsedLandingTarget(LandingTargetKind.Overview, null, normalized);
            return true;
        }

        if (normalized == "hub")
        {
            parsed = new ParsedLandingTarget(LandingTargetKind.Hub, null, normalized);
            return true;
        }

        const string workspacePrefix = "workspace:";
        if (normalized.StartsWith(workspacePrefix, StringComparison.Ordinal))
        {
            parsed = new ParsedLandingTarget(
                LandingTargetKind.Workspace,
                normalized[workspacePrefix.Length..],
                normalized
            );
            return true;
        }

        const string menuPrefix = "menu:";
        if (normalized.StartsWith(menuPrefix, StringComparison.Ordinal))
        {
            parsed = new ParsedLandingTarget(
                LandingTargetKind.MenuItem,
                normalized[menuPrefix.Length..],
                normalized
            );
            return true;
        }

        return false;
    }

    /// <summary>
    /// Returns <c>true</c> if <paramref name="raw"/> parses cleanly as a structured landing token.
    /// </summary>
    public static bool IsSyntaxValid(string? raw) => TryParse(raw, out _);
}
