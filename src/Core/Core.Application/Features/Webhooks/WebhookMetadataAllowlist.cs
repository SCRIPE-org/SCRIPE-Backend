namespace Core.Application.Features.Webhooks;

/// <summary>
/// Closed server-side allowlists for persisted webhook subscription presentation metadata.
/// Only ASCII identifiers mapped client-side to Lucide icons and Nexus tokens are accepted
/// to eliminate SVG, URL, and CSS injection vectors.
/// </summary>
public static class WebhookMetadataAllowlist
{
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
}
