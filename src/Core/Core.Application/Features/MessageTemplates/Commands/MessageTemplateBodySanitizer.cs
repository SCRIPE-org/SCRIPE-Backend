using System.Text.RegularExpressions;
using Core.Application.Features.Html;

namespace Core.Application.Features.MessageTemplates.Commands;

/// <summary>
/// Sanitizes user-authored HTML email templates while preserving valid Scriban placeholder
/// expressions inside <c>href</c>/<c>src</c> attributes (for example <c>{{LoginUrl}}</c>).
/// </summary>
internal static partial class MessageTemplateBodySanitizer
{
    private const string PlaceholderHostPrefix = "https://scripe-template-token.invalid/";

    public static string SanitizeEmailTemplateBody(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
            return body;

        var tokens = new List<string>();
        var protectedHtml = ScribanUrlAttributeRegex()
            .Replace(
                body,
                match =>
                {
                    var attr = match.Groups["attr"].Value;
                    var quote = match.Groups["quote"].Value;
                    var expr = match.Groups["expr"].Value;
                    var index = tokens.Count;
                    tokens.Add(expr);
                    return $"{attr}={quote}{PlaceholderHostPrefix}{index}{quote}";
                }
            );

        var sanitized = HtmlAllowlistSanitizer.SanitizeEmail(protectedHtml);

        for (var i = 0; i < tokens.Count; i++)
        {
            sanitized = sanitized.Replace(
                $"{PlaceholderHostPrefix}{i}",
                tokens[i],
                StringComparison.Ordinal
            );
        }

        return sanitized;
    }

    [GeneratedRegex(
        @"(?<attr>\b(?:href|src))\s*=\s*(?<quote>[""'])(?<expr>\{\{\s*[A-Za-z_][A-Za-z0-9_.]*\s*\}\})\k<quote>",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
    )]
    private static partial Regex ScribanUrlAttributeRegex();
}
