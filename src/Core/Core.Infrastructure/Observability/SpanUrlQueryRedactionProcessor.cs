using System.Diagnostics;
using OpenTelemetry;

namespace Core.Infrastructure.Observability;

/// <summary>
/// OpenTelemetry span processor that strips query strings and URI fragments from outbound
/// and inbound HTTP span attributes (<c>url.full</c>, <c>http.url</c>, <c>url.query</c>,
/// <c>http.target</c>) before export so OAuth <c>access_token</c>, <c>id_token</c>,
/// <c>code</c>, magic-link tokens, and webhook secrets never leak into trace backends.
/// </summary>
public sealed class SpanUrlQueryRedactionProcessor : BaseProcessor<Activity>
{
    private static readonly string[] FullUrlTagNames = ["url.full", "http.url", "http.target"];

    /// <inheritdoc />
    public override void OnEnd(Activity data)
    {
        if (data is null)
        {
            return;
        }

        foreach (var tagName in FullUrlTagNames)
        {
            if (data.GetTagItem(tagName) is string rawValue && HasQueryOrFragment(rawValue))
            {
                data.SetTag(tagName, StripQueryAndFragment(rawValue));
            }
        }

        if (data.GetTagItem("url.query") is not null)
        {
            data.SetTag("url.query", null);
        }
    }

    /// <summary>
    /// Removes any <c>?query</c> or <c>#fragment</c> suffix from a URL or target path.
    /// </summary>
    /// <param name="urlOrTarget">The raw URL or request target string.</param>
    /// <returns>The scheme/authority/path portion with query and fragment stripped.</returns>
    public static string StripQueryAndFragment(string? urlOrTarget)
    {
        if (string.IsNullOrEmpty(urlOrTarget))
        {
            return string.Empty;
        }

        var queryIdx = urlOrTarget.IndexOf('?', StringComparison.Ordinal);
        var fragmentIdx = urlOrTarget.IndexOf('#', StringComparison.Ordinal);

        var cutIdx = (queryIdx, fragmentIdx) switch
        {
            (>= 0, >= 0) => Math.Min(queryIdx, fragmentIdx),
            (>= 0, < 0) => queryIdx,
            (< 0, >= 0) => fragmentIdx,
            _ => -1,
        };

        return cutIdx >= 0 ? urlOrTarget[..cutIdx] : urlOrTarget;
    }

    private static bool HasQueryOrFragment(string value) =>
        value.Contains('?', StringComparison.Ordinal)
        || value.Contains('#', StringComparison.Ordinal);
}
