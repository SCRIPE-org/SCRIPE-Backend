using System.Text.RegularExpressions;

namespace Core.Application.Features.Webhooks;

/// <summary>
/// Closed server-side allowlists for persisted webhook subscription presentation metadata and tags.
/// Only ASCII identifiers mapped client-side to Lucide icons and Nexus tokens are accepted
/// to eliminate SVG, URL, and CSS injection vectors.
/// </summary>
public static partial class WebhookMetadataAllowlist
{
    /// <summary>Maximum distinct tags persisted on a webhook subscription.</summary>
    public const int MaxTags = 10;

    /// <summary>Maximum character length for a single normalized webhook tag.</summary>
    public const int MaxTagLength = 32;

    [GeneratedRegex("^[a-z0-9][a-z0-9._-]*$", RegexOptions.CultureInvariant)]
    private static partial Regex TagPattern();
    /// <summary>Permitted <c>WebhookSubscription.UseCase</c> values.</summary>
    public static readonly IReadOnlySet<string> UseCases = new HashSet<string>(
        [
            "system_integration",
            "mobile_app",
            "analytics",
            "automation",
            "connector",
            "testing",
            "custom",
        ],
        StringComparer.Ordinal
    );

    /// <summary>Permitted <c>WebhookSubscription.IconKey</c> Lucide icon identifiers.</summary>
    public static readonly IReadOnlySet<string> IconKeys = new HashSet<string>(
        [
            "server",
            "smartphone",
            "bar-chart-3",
            "zap",
            "plug",
            "flask-conical",
            "key-round",
            "shield",
            "globe",
            "database",
            "webhook",
            "code-2",
            "cpu",
            "layers",
        ],
        StringComparer.Ordinal
    );

    /// <summary>Permitted <c>WebhookSubscription.IconColor</c> Nexus semantic color tokens.</summary>
    public static readonly IReadOnlySet<string> IconColors = new HashSet<string>(
        ["lime", "sky", "violet", "amber", "emerald", "rose", "slate"],
        StringComparer.Ordinal
    );

    /// <summary>Checks whether <paramref name="value"/> is omitted or in <see cref="UseCases"/>.</summary>
    public static bool IsValidUseCase(string? value) =>
        string.IsNullOrEmpty(value) || UseCases.Contains(value);

    /// <summary>Checks whether <paramref name="value"/> is omitted or in <see cref="IconKeys"/>.</summary>
    public static bool IsValidIconKey(string? value) =>
        string.IsNullOrEmpty(value) || IconKeys.Contains(value);

    /// <summary>Checks whether <paramref name="value"/> is omitted or in <see cref="IconColors"/>.</summary>
    public static bool IsValidIconColor(string? value) =>
        string.IsNullOrEmpty(value) || IconColors.Contains(value);

    /// <summary>Normalizes omitted or blank strings to <c>null</c> while trimming non-empty inputs.</summary>
    public static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>Builds a 1–2 character uppercase monogram for owner display chips.</summary>
    public static string BuildInitials(string? displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName))
            return "U";

        var parts = displayName
            .Split([' ', '.', '_', '-', '@'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2)
            return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[1][0])}";

        var first = parts[0];
        return first.Length >= 2
            ? first[..2].ToUpperInvariant()
            : first.ToUpperInvariant();
    }

    /// <summary>
    /// Validates and normalizes webhook tags (trim, lowercase ASCII, deduplicate preserving order).
    /// Rejects tags exceeding <see cref="MaxTags"/>, <see cref="MaxTagLength"/>, or outside
    /// <c>^[a-z0-9][a-z0-9._-]*$</c>.
    /// </summary>
    public static bool TryNormalizeTags(
        string[]? rawTags,
        out string[] normalizedTags,
        out string? errorMessage
    )
    {
        if (rawTags is null || rawTags.Length == 0)
        {
            normalizedTags = [];
            errorMessage = null;
            return true;
        }

        var result = new List<string>(Math.Min(rawTags.Length, MaxTags));
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var raw in rawTags)
        {
            var tag = raw?.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(tag))
            {
                normalizedTags = [];
                errorMessage = "Webhook tags cannot be empty or whitespace.";
                return false;
            }

            if (tag.Length > MaxTagLength)
            {
                normalizedTags = [];
                errorMessage = $"Each webhook tag must be at most {MaxTagLength} characters.";
                return false;
            }

            if (!TagPattern().IsMatch(tag))
            {
                normalizedTags = [];
                errorMessage =
                    "Webhook tags must start with an ASCII letter or digit and contain only lowercase letters, digits, '.', '_', or '-'.";
                return false;
            }

            if (seen.Add(tag))
            {
                if (result.Count >= MaxTags)
                {
                    normalizedTags = [];
                    errorMessage = $"At most {MaxTags} distinct webhook tags are allowed.";
                    return false;
                }

                result.Add(tag);
            }
        }

        normalizedTags = result.ToArray();
        errorMessage = null;
        return true;
    }
}
