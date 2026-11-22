using Ganss.Xss;

namespace Core.Application.Features.Html;

/// <summary>
/// Allowlist HTML sanitizer, backed by AngleSharp's real HTML parser.
///
/// <para>
/// Replaces <c>EmailHtmlSanitizer</c>, which was a five-name regex denylist
/// (<c>script|iframe|embed|object|form</c>) plus a handful of attribute patterns. A denylist over
/// regex is the wrong shape for untrusted markup for two independent reasons. It is a permanent race
/// against browser parser quirks — every new way of spelling a script, every entity encoding, every
/// mutation-XSS trick has to be enumerated in advance. And a regex does not parse HTML at all, so it
/// cannot see the structure an actual browser will build: the old pattern
/// <c>&lt;script[^&gt;]*&gt;.*?&lt;/script&gt;</c> simply does not match a <c>&lt;script&gt;</c> that
/// is never closed, which a browser is nonetheless happy to execute.
/// </para>
///
/// <para>
/// An allowlist inverts the burden: anything not explicitly named is removed, so a construct nobody
/// anticipated fails closed. That is the only shape that holds without ongoing maintenance.
/// </para>
///
/// <para>
/// SANITIZE ON WRITE. Callers sanitize once, on the way in, so what is stored is already safe. The
/// alternative — sanitizing at render — trades one write path for every current and future read path,
/// exporter, and email template, each of which has to remember.
/// </para>
/// </summary>
public static class HtmlAllowlistSanitizer
{
    /// <summary>
    /// Sanitizes HTML destined for an email body or signature.
    ///
    /// <para>
    /// Email needs a more permissive allowlist than a web page does, and the reason is structural
    /// rather than a concession: mail clients strip <c>&lt;style&gt;</c> blocks and external
    /// stylesheets unpredictably, so email layout is built from tables and inline <c>style</c>
    /// attributes. Removing those would not harden anything — it would make the feature unusable
    /// while leaving the actual script vectors exactly as (un)blocked.
    /// </para>
    ///
    /// <para>
    /// What is permitted: text and structural markup, tables, links, images, and inline
    /// <c>style</c>. What is not, and cannot be re-permitted by accident because the allowlist is
    /// closed: <c>script</c>, <c>iframe</c>, <c>object</c>, <c>embed</c>, <c>form</c>, <c>base</c>,
    /// <c>meta</c>, every <c>on*</c> event handler, and every URL scheme except the four named below.
    /// </para>
    ///
    /// <para>
    /// <c>&lt;style&gt;</c> blocks are NOT permitted, unlike in the denylist this replaces, which
    /// preserved them deliberately. A stylesheet is a script vector in its own right — historically
    /// through <c>expression()</c> and <c>@import url(javascript:…)</c>, and today still through
    /// whatever a given mail client's CSS parser mishandles. Inline <c>style</c> attributes, which
    /// carry no at-rules and no selectors, cover what email layout actually needs.
    /// </para>
    /// </summary>
    public static string SanitizeEmail(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return html ?? string.Empty;
        }

        return BuildEmailSanitizer().Sanitize(html);
    }

    /// <summary>
    /// Sanitizes HTML destined for a stored rich-text value — tighter than
    /// <see cref="SanitizeEmail"/>, because a rich-text field is rendered inside the application's
    /// own pages rather than in a mail client.
    ///
    /// <para>
    /// No <c>style</c> attribute and no <c>img</c>: inline styles let untrusted content escape its
    /// container and overlay the surrounding UI (clickjacking a real control with fake chrome), and
    /// a remote image URL is a tracking beacon and an exfiltration channel that fires on render for
    /// every viewer. Neither is needed to write formatted prose.
    /// </para>
    ///
    /// <para>
    /// Its caller is <c>RichTextValueTypeHandler.Validate</c> (CustomFields.Application.ValueTypes),
    /// the write path for <c>CustomFieldValueType.RichText</c> (= 21) — the only caller this method
    /// has. The refusal of <c>style</c> and <c>img</c> is therefore LOAD-BEARING for every stored
    /// rich-text value in the product, not a hypothetical the way it was when this profile was first
    /// written: re-permitting either (for example to let pasted email-style content survive) would
    /// re-open the two vectors this profile exists to close — an inline-style overlay that can
    /// clickjack a real control with fake chrome, and a remote image URL that fires as a tracking
    /// beacon on every render — for every custom field of this type already stored, the next time it
    /// is edited and re-sanitized, and for every one stored from then on. Before touching either
    /// allowlist, re-read <c>Rich_text_permits_no_inline_style</c>,
    /// <c>Rich_text_lets_no_css_declaration_through_whatever_the_attribute_allowlist_says</c> and
    /// <c>Rich_text_permits_no_images_because_a_remote_url_is_a_beacon</c> in
    /// <c>HtmlAllowlistSanitizerTests</c> — they pin exactly this guarantee and are the tests a
    /// widened allowlist must still pass, not merely compile against. What is still true from when
    /// this profile had no caller: it was written and reviewed before any UI needed it, so the
    /// security decision was made in advance rather than in a hurry alongside one.
    /// </para>
    /// </summary>
    public static string SanitizeRichText(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return html ?? string.Empty;
        }

        return BuildRichTextSanitizer().Sanitize(html);
    }

    /// <summary>
    /// True when sanitizing would change the input — i.e. the markup contained something the
    /// allowlist refuses.
    ///
    /// <para>
    /// Lets a caller reject with an explanation instead of silently storing something different from
    /// what the user wrote. Silent rewriting is its own kind of failure: the user believes their
    /// content was accepted as typed.
    /// </para>
    ///
    /// <para>
    /// Expect this to be true for input that is merely untidy as well as for input that is
    /// dangerous, because the sanitizer normalises as it parses — unclosed tags get closed, attribute
    /// quoting is regularised. So this answers "was anything changed", never "was an attack
    /// attempted", and a caller must not log it as the latter.
    /// </para>
    ///
    /// <para>
    /// Has no caller today, and the email path deliberately does not use it: mail bodies routinely
    /// arrive with markup a strict allowlist trims, and rejecting a send because a pasted signature
    /// carried a <c>&lt;style&gt;</c> block would break the feature to no benefit. Reject-on-change
    /// belongs where the user authored the markup in an editor this product controls — the rich-text
    /// write path — which is why it is defined and tested here rather than invented then.
    /// </para>
    /// </summary>
    public static bool EmailSanitizationWouldChange(string? html) =>
        !string.Equals(html ?? string.Empty, SanitizeEmail(html), StringComparison.Ordinal);

    // A fresh instance per call. Ganss.Xss documents Sanitize as safe to call concurrently on a
    // shared instance, but that guarantee covers the sanitize path only and not the mutable
    // Allowed* collections configured below, which would be shared state. Constructing per call
    // costs a handful of set allocations against an operation that ends in an SMTP send or a
    // database write, so the trade is not close.
    private static HtmlSanitizer BuildEmailSanitizer()
    {
        var sanitizer = new HtmlSanitizer(
            new HtmlSanitizerOptions
            {
                AllowedTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    // Text and inline emphasis
                    "p",
                    "br",
                    "span",
                    "div",
                    "strong",
                    "b",
                    "em",
                    "i",
                    "u",
                    "s",
                    "small",
                    "sub",
                    "sup",
                    // Headings
                    "h1",
                    "h2",
                    "h3",
                    "h4",
                    "h5",
                    "h6",
                    // Lists
                    "ul",
                    "ol",
                    "li",
                    // Structure email layout actually depends on
                    "table",
                    "thead",
                    "tbody",
                    "tfoot",
                    "tr",
                    "td",
                    "th",
                    "caption",
                    "colgroup",
                    "col",
                    // Links, images, quotes, rules
                    "a",
                    "img",
                    "blockquote",
                    "hr",
                    "pre",
                    "code",
                },
                AllowedAttributes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "href",
                    "title",
                    "alt",
                    "src",
                    "width",
                    "height",
                    "align",
                    "valign",
                    "colspan",
                    "rowspan",
                    "border",
                    "cellpadding",
                    "cellspacing",
                    "bgcolor",
                    "dir",
                    "lang",
                    // Inline style only. No <style> element -- see the XML doc above.
                    "style",
                },
                AllowedCssProperties = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "color",
                    "background-color",
                    "background",
                    "font-size",
                    "font-family",
                    "font-weight",
                    "font-style",
                    "text-align",
                    "text-decoration",
                    "line-height",
                    "letter-spacing",
                    "margin",
                    "margin-top",
                    "margin-bottom",
                    "margin-left",
                    "margin-right",
                    "padding",
                    "padding-top",
                    "padding-bottom",
                    "padding-left",
                    "padding-right",
                    "border",
                    "border-top",
                    "border-bottom",
                    "border-left",
                    "border-right",
                    "border-radius",
                    "border-collapse",
                    "width",
                    "height",
                    "max-width",
                    "min-width",
                    "display",
                    "vertical-align",
                    "white-space",
                },
                AllowedSchemes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    // No javascript:, no data: (data:text/html is a script vector, and a data: image is
                    // an unbounded payload inline in the body), no vbscript:, no file:.
                    "http",
                    "https",
                    "mailto",
                    "tel",
                },
                // No CSS at-rules at all. @import is a remote fetch and a script vector.
                AllowedAtRules = new HashSet<AngleSharp.Css.Dom.CssRuleType>(),
                UriAttributes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "href",
                    "src",
                },
            }
        );

        // Drop the contents of a removed element, not just its tag. Keeping the text of a
        // <script> block would paste the script source into the visible body.
        sanitizer.KeepChildNodes = false;

        return sanitizer;
    }

    private static HtmlSanitizer BuildRichTextSanitizer()
    {
        var sanitizer = new HtmlSanitizer(
            new HtmlSanitizerOptions
            {
                AllowedTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "p",
                    "br",
                    "span",
                    "strong",
                    "b",
                    "em",
                    "i",
                    "u",
                    "s",
                    "h1",
                    "h2",
                    "h3",
                    "h4",
                    "h5",
                    "h6",
                    "ul",
                    "ol",
                    "li",
                    "a",
                    "blockquote",
                    "hr",
                    "pre",
                    "code",
                },
                AllowedAttributes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "href",
                    "title",
                    "dir",
                    "lang",
                },
                AllowedCssProperties = new HashSet<string>(StringComparer.OrdinalIgnoreCase),
                AllowedSchemes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "http",
                    "https",
                    "mailto",
                    "tel",
                },
                // No CSS at-rules at all. @import is a remote fetch and a script vector.
                AllowedAtRules = new HashSet<AngleSharp.Css.Dom.CssRuleType>(),
                UriAttributes = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "href" },
            }
        );

        sanitizer.KeepChildNodes = false;

        return sanitizer;
    }
}
