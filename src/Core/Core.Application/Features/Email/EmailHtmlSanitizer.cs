using System.Text.RegularExpressions;

namespace Core.Application.Features.Email;

/// <summary>
/// Shared HTML sanitizer for email content.
/// Strips dangerous tags and inline event handlers while preserving
/// email-safe HTML constructs like inline styles and style blocks.
/// </summary>
public static class EmailHtmlSanitizer
{
    /// <summary>
    /// Tags that are always dangerous in email context.
    /// Note: &lt;style&gt; is intentionally NOT included — email HTML relies on
    /// inline &lt;style&gt; blocks for layout. MediaQuery-based responsiveness,
    /// button styling, and table layouts all depend on &lt;style&gt; tags.
    /// </summary>
    private static readonly string[] DangerousTags =
    {
        "script",
        "iframe",
        "embed",
        "object",
        "form",
    };

    /// <summary>
    /// Sanitizes HTML content for safe email delivery.
    /// Removes script tags, event handlers, and javascript: protocol usage
    /// while preserving style blocks and inline styles.
    /// </summary>
    public static string Sanitize(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return html;

        // Remove dangerous tags and their content
        foreach (var tag in DangerousTags)
        {
            html = Regex.Replace(
                html,
                $@"<{tag}[^>]*>.*?</{tag}>",
                string.Empty,
                RegexOptions.IgnoreCase | RegexOptions.Singleline
            );
            // Also remove self-closing variants
            html = Regex.Replace(html, $@"<{tag}[^>]*/\s*>", string.Empty, RegexOptions.IgnoreCase);
        }

        // Remove inline event handlers (onclick, onload, onerror, etc.)
        html = Regex.Replace(
            html,
            @"\s+on\w+\s*=\s*([""'][^""']*[""']|\S+)",
            string.Empty,
            RegexOptions.IgnoreCase
        );

        // Remove javascript: protocol in href/src attributes
        html = Regex.Replace(
            html,
            @"(href|src)\s*=\s*([""'])\s*javascript\s*:[^""']*\2",
            "$1=$2#$2",
            RegexOptions.IgnoreCase
        );

        return html;
    }
}
