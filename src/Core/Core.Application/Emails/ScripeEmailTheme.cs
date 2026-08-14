using System.Net;
using System.Text.RegularExpressions;

namespace Core.Application.Emails;

/// <summary>
/// Semantic tone for themed email components (buttons, callouts, badges).
/// </summary>
public enum EmailTone
{
    Brand,
    Info,
    Success,
    Warning,
    Danger,
}

/// <summary>
/// The canvas an email document is painted on.
/// </summary>
public enum EmailCanvas
{
    /// <summary>Void canvas. The default for every transactional message.</summary>
    Dark,

    /// <summary>
    /// Light canvas, reserved for print-intended mail (invoices, receipts, statements).
    /// Most clients print with backgrounds disabled, so a dark document prints as
    /// near-invisible text on white paper.
    /// </summary>
    Light,
}

/// <summary>
/// SCRIPE email design system — the single source of truth for all transactional email visuals.
/// Implements the Relay vNext identity:
///   • Signal Lime #C6FF00 as the brand signal, on a Void/Ink canvas
///   • Ink #0D0D0E is the only legal foreground on a Lime fill — the tone tuple carries a
///     Foreground slot so a call site cannot express any other pairing
///   • Neutral Void → Ink → Carbon → Graphite structure, flat matte fills, hairline edges
///   • No gradients, no colored glow, no side-stripe decoration, no uppercase eyebrows
///
/// Rendering contract:
///   • One canvas, expressed 100% inline — there is no prefers-color-scheme block. Clients
///     transform light mail toward dark but leave already-dark mail alone, and Gmail supports
///     no color-scheme query on any platform, so a dark inline document is the only shape
///     that renders the same everywhere.
///   • Bulletproof table-based HTML: 600px max width, role="presentation", no flexbox/grid.
///   • RTL-aware (Arabic): direction is emitted on every block-level table, never only on
///     &lt;html&gt;, because Gmail discards &lt;html&gt;/&lt;head&gt; and rewrites the body to a div.
/// </summary>
public static class ScripeEmailTheme
{
    // ── Dark canvas (default; emitted inline on every element and bgcolor attribute) ──
    public const string Canvas = "#050506"; // Void — body and outer table
    public const string Surface = "#0D0D0E"; // Ink — the 600px panel
    public const string Raised = "#151719"; // Carbon — cards, code box, callouts, metric tiles
    public const string Subtle = "#1D2022"; // chips nested inside a raised surface
    public const string Edge = "#2C3033"; // hairlines and row rules
    public const string EdgeStrong = "#3F4347"; // Graphite — card borders, panel accent bar

    // TextPrimary, TextBody and FontStack are referenced by name from consumer modules.
    // Renaming them is a breaking change across the email producers; change values only.
    public const string TextPrimary = "#F7F8F5";
    public const string TextBody = "#B9BDB8";
    public const string TextMuted = "#B9BDB8";
    public const string TextFaint = "#8C918D";

    public const string Accent = "#C6FF00"; // Signal Lime — fill anywhere, text on dark only
    public const string OnAccent = "#0D0D0E"; // Ink — the only legal foreground on a Lime fill

    // Flat blends of Signal Lime over Ink. Outlook ignores rgba() in bgcolor, so the alpha is
    // resolved here into named values rather than concatenated at call sites.
    public const string AccentWash = "#232A0C"; // Lime 12% over Ink
    public const string AccentEdge = "#45560A"; // Lime 30% over Ink

    // ── Light canvas (EmailCanvas.Light — print-intended mail only) ──
    public const string LCanvas = "#F7F8F5";
    public const string LSurface = "#F7F8F5";
    public const string LRaised = "#EEF0EB";
    public const string LEdge = "#D5D9D3";
    public const string LEdgeStrong = "#AEB4AD";
    public const string LTextPrimary = "#0D0D0E";
    public const string LTextBody = "#4B504C";
    public const string LTextFaint = "#6F756F";
    public const string LAccentText = "#4C6200"; // Signal Lime is never text on a light surface
    public const string LOnAccent = "#0D0D0E"; // a Lime fill still takes Ink on light

    // 'Noto Sans Arabic' is required: Roboto and Helvetica Neue carry no Arabic, so Android and
    // Linux clients otherwise fall through to an unstyled generic sans.
    public const string FontStack =
        "-apple-system,'Segoe UI',Roboto,'Noto Sans Arabic',Arial,sans-serif";

    // ── Palette resolution ──

    private readonly record struct Skin(
        string Page,
        string Panel,
        string Card,
        string Chip,
        string Edge,
        string EdgeStrong,
        string Primary,
        string Body,
        string Muted,
        string Faint,
        string AccentText,
        string AccentFill,
        string OnAccentFill
    );

    private static Skin Of(EmailCanvas canvas) =>
        canvas == EmailCanvas.Light
            ? new Skin(
                LCanvas,
                LSurface,
                LRaised,
                LSurface,
                LEdge,
                LEdgeStrong,
                LTextPrimary,
                LTextBody,
                LTextBody,
                LTextFaint,
                LAccentText,
                Accent,
                LOnAccent
            )
            : new Skin(
                Canvas,
                Surface,
                Raised,
                Subtle,
                Edge,
                EdgeStrong,
                TextPrimary,
                TextBody,
                TextMuted,
                TextFaint,
                Accent,
                Accent,
                OnAccent
            );

    // ── Semantic tones: (fill, foreground on that fill, text, tinted bg, border) ──
    // Foreground exists so that white-on-Lime cannot be expressed. Every dark-canvas fill is a
    // bright color, so its foreground is Ink; every light-canvas semantic fill is dark, so its
    // foreground is the light canvas value.
    private static (string Fill, string Foreground, string Text, string Bg, string Border) Tone(
        EmailTone tone,
        EmailCanvas canvas = EmailCanvas.Dark
    ) =>
        canvas == EmailCanvas.Light
            ? tone switch
            {
                EmailTone.Success => ("#16784A", LCanvas, "#16784A", LRaised, LEdge),
                EmailTone.Warning => ("#765700", LCanvas, "#765700", LRaised, LEdge),
                EmailTone.Danger => ("#B4232A", LCanvas, "#B4232A", LRaised, LEdge),
                EmailTone.Info => ("#0B5D85", LCanvas, "#0B5D85", LRaised, LEdge),
                _ => (Accent, LOnAccent, LAccentText, LRaised, LEdge),
            }
            : tone switch
            {
                EmailTone.Success => ("#61D49A", OnAccent, "#61D49A", "#1E2E28", "#2C5040"),
                EmailTone.Warning => ("#F2C94C", OnAccent, "#F2C94C", "#302C1F", "#574C28"),
                EmailTone.Danger => ("#FF6B6B", OnAccent, "#FF6B6B", "#312123", "#5B3032"),
                EmailTone.Info => ("#7DD3FC", OnAccent, "#7DD3FC", "#222E34", "#344F5D"),
                _ => (Accent, OnAccent, Accent, AccentWash, AccentEdge),
            };

    // §10: a callout must not signal its severity by color alone.
    private static string ToneLabel(EmailTone tone, bool rtl) =>
        tone switch
        {
            EmailTone.Success => rtl ? "تم بنجاح" : "Confirmed",
            EmailTone.Warning => rtl ? "إجراء مطلوب" : "Action needed",
            EmailTone.Danger => rtl ? "تنبيه هام" : "Important",
            EmailTone.Info => rtl ? "معلومة" : "Info",
            _ => rtl ? "ملاحظة" : "Note",
        };

    private static string Dir(bool rtl) => rtl ? "rtl" : "ltr";

    private static string Start(bool rtl) => rtl ? "right" : "left";

    private static string End(bool rtl) => rtl ? "left" : "right";

    /// <summary>
    /// HTML-encodes untrusted text for safe interpolation into an email body.
    /// </summary>
    public static string H(string? value) => WebUtility.HtmlEncode(value ?? string.Empty) ?? string.Empty;

    // ── Render-time minification ──
    //
    // Both expressions are deliberately conservative:
    //  • Conditional comments are load-bearing markup. Stripping any part of "<!--[if …]>",
    //    "<!--<![endif]-->" or the downlevel-revealed pair "<!--[if !mso]><!-- -->" either
    //    deletes the Outlook VML button or comments out the non-Outlook button that follows it.
    //  • Whitespace is collapsed only where it spans a newline, i.e. source indentation. A run
    //    of spaces between two tags on one line can be a meaningful word gap in caller content.
    //  • Neither expression can place two braces next to each other, which matters because
    //    component output is stored in Scriban templates where "{{" is executable syntax.
    private static readonly Regex CommentRx =
        new(@"(?<!\]>)<!--(?!\[if|<!\[endif)[\s\S]*?-->", RegexOptions.Compiled);

    private static readonly Regex IndentRx = new(@">\s*\n\s*<", RegexOptions.Compiled);

    private static string Minify(string html) =>
        IndentRx.Replace(CommentRx.Replace(html, string.Empty), "><").Trim();

    // ════════════════════════════════════════════════════════════════════════
    //  PAGE SHELL
    // ════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Wraps content in the full branded email document: single-canvas shell, logo header,
    /// Graphite accent bar, panel, and branded footer.
    /// </summary>
    public static string Page(
        string title,
        string tagline,
        string contentHtml,
        string? logoUrl = null,
        bool rtl = false,
        string? footerNote = null,
        string? preheader = null,
        string brandName = "SCRIPE",
        EmailCanvas canvas = EmailCanvas.Dark
    )
    {
        var skin = Of(canvas);
        var lang = rtl ? "ar" : "en";
        var dir = Dir(rtl);
        var align = Start(rtl);
        var scheme = canvas == EmailCanvas.Light ? "light dark" : "dark light";
        var year = DateTime.UtcNow.Year;
        var note =
            footerNote
            ?? (
                rtl
                    ? "هذه رسالة آلية — يرجى عدم الرد عليها مباشرة."
                    : "This is an automated message — please do not reply directly to this email."
            );
        var rights = rtl ? "جميع الحقوق محفوظة." : "All rights reserved.";

        var wordmarkPad = rtl ? "14px 6px 0 0" : "14px 0 0 6px";
        var soloWordmarkPad = rtl ? "0 8px 0 0" : "0 0 0 8px";

        // The alt text is styled because an unstyled alt renders in the client's default
        // near-black and disappears on the Ink canvas when images are blocked.
        var logoBlock = !string.IsNullOrWhiteSpace(logoUrl)
            ? $"""
              <img src="{logoUrl}" width="72" height="72" alt="{brandName}" border="0" class="scripe-logo" style="display:block;border:0;outline:none;text-decoration:none;font-family:Arial,sans-serif;font-size:16px;font-weight:700;line-height:72px;text-align:center;color:{skin.AccentText};" />
              <div class="scripe-wordmark" style="font-family:{FontStack};font-size:14px;font-weight:700;letter-spacing:6px;color:{skin.Primary};padding:{wordmarkPad};">{brandName}</div>
              """
            : $"""<div class="scripe-wordmark" style="font-family:{FontStack};font-size:26px;font-weight:800;letter-spacing:8px;color:{skin.Primary};padding:{soloWordmarkPad};">{brandName}</div>""";

        var preheaderBlock = string.IsNullOrWhiteSpace(preheader)
            ? ""
            : $"""<div style="display:none;font-size:1px;line-height:1px;max-height:0;max-width:0;opacity:0;overflow:hidden;mso-hide:all;">{preheader}</div>""";

        var document = $$"""
            <!DOCTYPE html>
            <html lang="{{lang}}" dir="{{dir}}" xmlns:v="urn:schemas-microsoft-com:vml" xmlns:o="urn:schemas-microsoft-com:office:office">
            <head>
              <meta charset="utf-8" />
              <meta name="viewport" content="width=device-width,initial-scale=1" />
              <meta http-equiv="X-UA-Compatible" content="IE=edge" />
              <meta name="color-scheme" content="{{scheme}}" />
              <meta name="supported-color-schemes" content="{{scheme}}" />
              <title>{{title}}</title>
              <!--[if gte mso 9]>
              <xml><o:OfficeDocumentSettings><o:AllowPNG/><o:PixelsPerInch>96</o:PixelsPerInch></o:OfficeDocumentSettings></xml>
              <![endif]-->
              <style>
                :root { color-scheme: {{scheme}}; supported-color-schemes: {{scheme}}; }
                table { border-collapse:collapse; mso-table-lspace:0pt; mso-table-rspace:0pt; }
                img { border:0; outline:none; -ms-interpolation-mode:bicubic; display:block; }
                body { margin:0; padding:0; width:100% !important; -webkit-text-size-adjust:100%; -ms-text-size-adjust:100%; }
                a[x-apple-data-detectors] { color:inherit !important; text-decoration:none !important; font-size:inherit !important; font-family:inherit !important; font-weight:inherit !important; line-height:inherit !important; }
                u + #body a, #MessageViewBody a { color:inherit; text-decoration:none; }
                @media only screen and (max-width:600px) {
                  .scripe-page-td { padding:20px 8px !important; }
                  .scripe-panel-hero { padding:24px 16px 4px !important; }
                  .scripe-panel-content { padding:20px 16px 24px !important; }
                  .scripe-card { padding:16px 14px !important; }
                  .scripe-metric-cell { display:block !important; width:100% !important; padding:0 0 12px 0 !important; }
                  .scripe-metric-cell-last { padding-bottom:0 !important; }
                  .scripe-metric-gap { display:none !important; }
                  .scripe-logo { width:56px !important; height:56px !important; }
                  .scripe-wordmark { font-size:12px !important; letter-spacing:4px !important; }
                  .scripe-step-num-td { padding-right:8px !important; padding-left:0 !important; }
                  .scripe-step-num-td-rtl { padding-left:8px !important; padding-right:0 !important; }
                }
              </style>
            </head>
            <body id="body" style="margin:0;padding:0;width:100%;background-color:{{skin.Page}};-webkit-font-smoothing:antialiased;">
              {{preheaderBlock}}
              <table role="presentation" dir="{{dir}}" width="100%" cellpadding="0" cellspacing="0" border="0" bgcolor="{{skin.Page}}" style="background-color:{{skin.Page}};">
                <tr>
                  <td class="scripe-page-td" align="center" style="padding:40px 12px;background-color:{{skin.Page}};">
                    <table role="presentation" dir="{{dir}}" width="600" cellpadding="0" cellspacing="0" border="0" style="width:600px;max-width:100%;">

                      <tr>
                        <td align="center" style="padding:0 0 24px;">
                          {{logoBlock}}
                        </td>
                      </tr>

                      <tr>
                        <td bgcolor="{{skin.Panel}}" style="background-color:{{skin.Panel}};border:1px solid {{skin.Edge}};border-radius:16px;">
                          <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0">
                            <tr>
                              <td height="4" bgcolor="{{skin.EdgeStrong}}" style="height:4px;line-height:4px;font-size:4px;mso-line-height-rule:exactly;background-color:{{skin.EdgeStrong}};border-radius:16px 16px 0 0;">&#8202;</td>
                            </tr>
                            <tr>
                              <td class="scripe-panel-hero" align="center" style="padding:32px 32px 4px;">
                                <h1 style="margin:0 0 10px;font-family:{{FontStack}};font-size:26px;line-height:32px;mso-line-height-rule:exactly;font-weight:700;letter-spacing:-0.3px;color:{{skin.Primary}};">{{title}}</h1>
                                <p style="margin:0;font-family:{{FontStack}};font-size:14px;line-height:22px;mso-line-height-rule:exactly;color:{{skin.Muted}};">{{tagline}}</p>
                              </td>
                            </tr>
                            <tr>
                              <td class="scripe-panel-content" dir="{{dir}}" style="padding:24px 32px 32px;font-family:{{FontStack}};font-size:15px;line-height:26px;mso-line-height-rule:exactly;color:{{skin.Body}};text-align:{{align}};">
                                {{contentHtml}}
                              </td>
                            </tr>
                          </table>
                        </td>
                      </tr>

                      <tr>
                        <td align="center" style="padding:24px 24px 0;">
                          <p style="margin:0 0 8px;font-family:{{FontStack}};font-size:12px;line-height:18px;mso-line-height-rule:exactly;color:{{skin.Muted}};">{{note}}</p>
                          <p style="margin:0;font-family:{{FontStack}};font-size:12px;line-height:18px;mso-line-height-rule:exactly;color:{{skin.Faint}};">&copy; {{year}} {{brandName}}. {{rights}}</p>
                        </td>
                      </tr>

                    </table>
                  </td>
                </tr>
              </table>
            </body>
            </html>
            """;

        return Minify(document);
    }

    // ════════════════════════════════════════════════════════════════════════
    //  COMPONENTS
    // ════════════════════════════════════════════════════════════════════════

    /// <summary>Standard paragraph.</summary>
    public static string P(string html, bool rtl = false, EmailCanvas canvas = EmailCanvas.Dark) =>
        $"""<p dir="{Dir(rtl)}" style="margin:0 0 16px;font-family:{FontStack};font-size:15px;line-height:26px;mso-line-height-rule:exactly;color:{Of(canvas).Body};text-align:{Start(rtl)};">{html}</p>""";

    /// <summary>Small muted footnote paragraph (centered).</summary>
    public static string Muted(string html, bool rtl = false, EmailCanvas canvas = EmailCanvas.Dark) =>
        $"""<p dir="{Dir(rtl)}" style="margin:16px 0 0;font-family:{FontStack};font-size:13px;line-height:20px;mso-line-height-rule:exactly;color:{Of(canvas).Muted};text-align:center;">{html}</p>""";

    /// <summary>Emphasized inline text carrying the brand accent.</summary>
    public static string Em(string text, EmailCanvas canvas = EmailCanvas.Dark) =>
        $"""<strong style="font-weight:700;color:{Of(canvas).AccentText};">{text}</strong>""";

    /// <summary>Emphasized inline text in the primary text color.</summary>
    public static string Strong(string text, EmailCanvas canvas = EmailCanvas.Dark) =>
        $"""<strong style="font-weight:700;color:{Of(canvas).Primary};">{text}</strong>""";

    /// <summary>
    /// Bulletproof CTA button. The Word engine drops padding on an inline-block anchor, so the
    /// height comes from an exact line-height on a fixed width; the VML branch gives Outlook a
    /// rounded fill it can actually render.
    /// </summary>
    public static string Button(
        string url,
        string label,
        EmailTone tone = EmailTone.Brand,
        bool rtl = false,
        EmailCanvas canvas = EmailCanvas.Dark
    )
    {
        var (fill, fg, _, _, _) = Tone(tone, canvas);
        var w = Math.Max(200, label.Length * 10 + 84); // VML cannot auto-size
        const int arc = 25; // radius 12 / height 48 * 100

        return $"""
            <table role="presentation" dir="{Dir(rtl)}" cellpadding="0" cellspacing="0" border="0" align="center" style="margin:26px auto;border-collapse:collapse;mso-table-lspace:0pt;mso-table-rspace:0pt;">
              <tr><td align="center">
                <!--[if mso]>
                <v:roundrect xmlns:v="urn:schemas-microsoft-com:vml"
                             xmlns:w="urn:schemas-microsoft-com:office:word"
                             href="{url}" arcsize="{arc}%"
                             style="height:48px;v-text-anchor:middle;width:{w}px;"
                             fillcolor="{fill}" strokecolor="{fill}">
                  <w:anchorlock/>
                  <center style="color:{fg};font-family:Arial,sans-serif;font-size:15px;font-weight:bold;">{label}</center>
                </v:roundrect>
                <![endif]-->
                <!--[if !mso]><!-- -->
                <a href="{url}" style="background-color:{fill};border-radius:12px;color:{fg};display:inline-block;font-family:{FontStack};font-size:15px;font-weight:700;line-height:48px;text-align:center;text-decoration:none;width:{w}px;-webkit-text-size-adjust:none;mso-hide:all;">{label}</a>
                <!--<![endif]-->
              </td></tr>
            </table>
            """;
    }

    /// <summary>
    /// One-time code display (OTP / verification codes). The span is pinned to LTR because an
    /// alphanumeric code inside an RTL document reorders under the bidi algorithm, and the
    /// text-indent compensates the trailing letter-spacing so the digits stay optically centered.
    /// </summary>
    public static string CodeBox(string code, bool rtl = false, EmailCanvas canvas = EmailCanvas.Dark)
    {
        var skin = Of(canvas);
        return $"""
            <table role="presentation" dir="{Dir(rtl)}" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin:24px 0;">
              <tr>
                <td align="center" bgcolor="{skin.Card}" style="background-color:{skin.Card};border:1px solid {skin.EdgeStrong};border-radius:12px;padding:24px 16px;">
                  <span dir="ltr" style="font-family:'Courier New',Courier,monospace;font-size:34px;line-height:40px;mso-line-height-rule:exactly;font-weight:700;letter-spacing:12px;text-indent:12px;color:{skin.AccentText};">{code}</span>
                </td>
              </tr>
            </table>
            """;
    }

    /// <summary>Flat raised card wrapping arbitrary inner HTML.</summary>
    public static string Card(
        string innerHtml,
        string? heading = null,
        bool rtl = false,
        EmailCanvas canvas = EmailCanvas.Dark
    )
    {
        var skin = Of(canvas);
        var headingHtml = string.IsNullOrWhiteSpace(heading)
            ? ""
            : $"""<div style="font-family:{FontStack};font-size:17px;line-height:24px;mso-line-height-rule:exactly;font-weight:600;color:{skin.Primary};padding:0 0 12px;text-align:{Start(rtl)};">{heading}</div>""";
        return $"""
            <table role="presentation" dir="{Dir(rtl)}" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin:20px 0;">
              <tr>
                <td class="scripe-card" bgcolor="{skin.Card}" style="background-color:{skin.Card};border:1px solid {skin.EdgeStrong};border-radius:12px;padding:20px 24px;">
                  {headingHtml}{innerHtml}
                </td>
              </tr>
            </table>
            """;
    }

    /// <summary>Table wrapper for <see cref="Row"/> entries (place inside a Card).</summary>
    public static string Rows(params string[] rows) =>
        $"""<table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0">{string.Concat(rows)}</table>""";

    /// <summary>
    /// Label/value detail row. Highlight renders the value larger in the brand accent. Pass
    /// <paramref name="isLast"/> on the final row to drop its rule; :last-child is unreliable in email.
    /// </summary>
    public static string Row(
        string label,
        string value,
        bool highlight = false,
        bool rtl = false,
        bool isLast = false,
        EmailCanvas canvas = EmailCanvas.Dark
    )
    {
        var skin = Of(canvas);
        var rule = isLast ? "" : $"border-bottom:1px solid {skin.Edge};";
        var valueStyle = highlight
            ? $"font-family:{FontStack};font-size:17px;line-height:24px;mso-line-height-rule:exactly;font-weight:700;color:{skin.AccentText};"
            : $"font-family:{FontStack};font-size:14px;line-height:20px;mso-line-height-rule:exactly;font-weight:600;color:{skin.Primary};";
        return $"""
            <tr>
              <td align="{Start(rtl)}" style="padding:10px 0;font-family:{FontStack};font-size:13px;line-height:20px;mso-line-height-rule:exactly;color:{skin.Muted};{rule}">{label}</td>
              <td align="{End(rtl)}" style="padding:10px 0;{valueStyle}{rule}">{value}</td>
            </tr>
            """;
    }

    /// <summary>
    /// Toned callout block (security notes, warnings, urgent notices). Carries a short text
    /// label so severity is never conveyed by color alone.
    /// </summary>
    public static string Callout(
        string html,
        EmailTone tone = EmailTone.Brand,
        bool rtl = false,
        EmailCanvas canvas = EmailCanvas.Dark
    )
    {
        var (_, _, text, bg, border) = Tone(tone, canvas);
        var skin = Of(canvas);
        var align = Start(rtl);
        // The tone color lives on the label, not the message: Signal Lime is never body copy,
        // and long runs of tinted text read worse than neutral text under a colored label.
        return $"""
            <table role="presentation" dir="{Dir(rtl)}" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin:20px 0;">
              <tr>
                <td bgcolor="{bg}" style="background-color:{bg};border:1px solid {border};border-radius:12px;padding:14px 18px;text-align:{align};">
                  <div style="font-family:{FontStack};font-size:14px;line-height:20px;mso-line-height-rule:exactly;font-weight:700;color:{text};padding:0 0 4px;">{ToneLabel(tone, rtl)}</div>
                  <div style="font-family:{FontStack};font-size:13px;line-height:20px;mso-line-height-rule:exactly;color:{skin.Body};">{html}</div>
                </td>
              </tr>
            </table>
            """;
    }

    /// <summary>
    /// Small status pill (e.g. PAID, EXPIRING). Sized at 14px because Signal Lime type below
    /// that fringes under subpixel antialiasing.
    /// </summary>
    public static string Badge(
        string text,
        EmailTone tone = EmailTone.Brand,
        bool rtl = false,
        EmailCanvas canvas = EmailCanvas.Dark
    )
    {
        var (_, _, color, bg, border) = Tone(tone, canvas);
        return $"""<span dir="{Dir(rtl)}" style="display:inline-block;background-color:{bg};border:1px solid {border};color:{color};padding:4px 12px;border-radius:22px;font-family:{FontStack};font-size:14px;line-height:20px;mso-line-height-rule:exactly;font-weight:700;letter-spacing:0.4px;">{text}</span>""";
    }

    /// <summary>"Button not working?" fallback link card.</summary>
    public static string LinkFallback(string url, bool rtl = false, EmailCanvas canvas = EmailCanvas.Dark)
    {
        var skin = Of(canvas);
        var hint = rtl
            ? "إذا لم يعمل الزر، انسخ هذا الرابط والصقه في متصفحك:"
            : "If the button doesn't work, copy and paste this link into your browser:";
        return Card(
            // The URL is underlined rather than accent-colored: it wraps across several lines at
            // 13px, and Signal Lime is only legible as type at 14px and above.
            $"""
            <p style="margin:0 0 6px;font-family:{FontStack};font-size:12px;line-height:18px;mso-line-height-rule:exactly;color:{skin.Muted};">{hint}</p>
            <a href="{url}" dir="ltr" style="font-family:{FontStack};font-size:13px;line-height:20px;mso-line-height-rule:exactly;color:{skin.Primary};text-decoration:underline;word-break:break-all;">{url}</a>
            """,
            rtl: rtl,
            canvas: canvas
        );
    }

    /// <summary>Numbered onboarding/step list.</summary>
    public static string Steps(params (string Title, string Description)[] steps) =>
        Steps(false, EmailCanvas.Dark, steps);

    /// <summary>Numbered onboarding/step list (supports optional RTL).</summary>
    public static string Steps(bool rtl, params (string Title, string Description)[] steps) =>
        Steps(rtl, EmailCanvas.Dark, steps);

    /// <summary>
    /// Numbered onboarding/step list. Only the first step carries the Lime chip — it is the
    /// current step; the rest are neutral.
    /// </summary>
    public static string Steps(
        bool rtl,
        EmailCanvas canvas,
        params (string Title, string Description)[] steps
    )
    {
        var skin = Of(canvas);
        var numPadding = rtl ? "10px 0 10px 12px" : "10px 12px 10px 0";
        var numClass = rtl ? "scripe-step-num-td scripe-step-num-td-rtl" : "scripe-step-num-td";
        var rows = string.Concat(
            steps.Select(
                (s, i) =>
                {
                    var isCurrent = i == 0;
                    var chipBg = isCurrent ? skin.AccentFill : skin.Chip;
                    var chipEdge = isCurrent ? skin.AccentFill : skin.Edge;
                    var chipFg = isCurrent ? skin.OnAccentFill : skin.Muted;
                    var numTd = $"""
                      <td class="{numClass}" valign="top" width="36" style="padding:{numPadding};">
                        <table role="presentation" cellpadding="0" cellspacing="0" border="0"><tr>
                          <td align="center" width="26" height="26" bgcolor="{chipBg}" style="width:26px;height:26px;background-color:{chipBg};border:1px solid {chipEdge};border-radius:12px;font-family:{FontStack};font-size:12px;line-height:24px;mso-line-height-rule:exactly;font-weight:700;color:{chipFg};">{i + 1}</td>
                        </tr></table>
                      </td>
                    """;
                    var textTd = $"""
                      <td valign="top" style="padding:10px 0;font-family:{FontStack};font-size:14px;line-height:22px;mso-line-height-rule:exactly;color:{skin.Body};text-align:{Start(rtl)};">
                        <strong style="font-weight:700;color:{skin.Primary};">{s.Title}</strong> — {s.Description}
                      </td>
                    """;

                    return $"""
                    <tr>
                      {(rtl ? textTd + numTd : numTd + textTd)}
                    </tr>
                    """;
                }
            )
        );
        return Card(
            $"""<table role="presentation" dir="{Dir(rtl)}" width="100%" cellpadding="0" cellspacing="0" border="0">{rows}</table>""",
            rtl: rtl,
            canvas: canvas
        );
    }

    /// <summary>Equal-width metric tiles (analytics / report emails). Max 3 per row.</summary>
    public static string Metrics(params (string Value, string Label, EmailTone Tone)[] metrics) =>
        Metrics(false, EmailCanvas.Dark, metrics);

    /// <summary>
    /// Equal-width metric tiles. Widths are fixed pixels, not percentages: Outlook miscomputes a
    /// percentage td width combined with padding, and integer percentages never sum to 100.
    /// </summary>
    public static string Metrics(
        bool rtl,
        EmailCanvas canvas,
        params (string Value, string Label, EmailTone Tone)[] metrics
    )
    {
        const int contentWidth = 536; // 600px panel minus 32px content padding each side
        const int gap = 12;

        var skin = Of(canvas);
        var count = Math.Max(1, metrics.Length);
        var tile = Math.Max(60, (contentWidth - (gap * (count - 1))) / count);

        var cells = string.Concat(
            metrics.Select(
                (m, idx) =>
                {
                    var (_, _, color, bg, border) = Tone(m.Tone, canvas);
                    var isLast = idx == metrics.Length - 1;
                    var cellClass = isLast
                        ? "scripe-metric-cell scripe-metric-cell-last"
                        : "scripe-metric-cell";
                    var spacer = isLast
                        ? ""
                        : $"""<td class="scripe-metric-gap" width="{gap}" style="width:{gap}px;font-size:1px;line-height:1px;">&#8202;</td>""";
                    return $"""
                        <td class="{cellClass}" valign="top" width="{tile}" style="width:{tile}px;">
                          <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0">
                            <tr>
                              <td align="center" bgcolor="{bg}" style="background-color:{bg};border:1px solid {border};border-radius:12px;padding:18px 8px;">
                                <div style="font-family:{FontStack};font-size:24px;line-height:30px;mso-line-height-rule:exactly;font-weight:700;color:{color};">{m.Value}</div>
                                <div style="font-family:{FontStack};font-size:12px;line-height:18px;mso-line-height-rule:exactly;font-weight:600;color:{skin.Muted};padding-top:6px;">{m.Label}</div>
                              </td>
                            </tr>
                          </table>
                        </td>
                        """ + spacer;
                }
            )
        );
        return $"""
            <table role="presentation" dir="{Dir(rtl)}" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin:20px 0;">
              <tr>{cells}</tr>
            </table>
            """;
    }

    /// <summary>
    /// Builds the absolute SCRIPE logo URL served by the frontend
    /// (<c>{frontendBaseUrl}/brand/app-logo-1024.png</c>). Returns null when the configured base
    /// URL is missing or is not an absolute http(s) address — a relative or internal-scheme value
    /// resolves to nothing in a mail client, so no image is better than a broken one.
    /// </summary>
    public static string? LogoUrl(string? frontendBaseUrl) =>
        Uri.TryCreate(frontendBaseUrl, UriKind.Absolute, out var baseUri)
        && (baseUri.Scheme == Uri.UriSchemeHttp || baseUri.Scheme == Uri.UriSchemeHttps)
            ? $"{baseUri.GetLeftPart(UriPartial.Path).TrimEnd('/')}/brand/app-logo-1024.png?v=1"
            : null;
}
