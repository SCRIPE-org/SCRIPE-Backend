using System.Text.RegularExpressions;

namespace Entitlements.Application.Emails;

/// <summary>
/// Resolved, ready-to-render tenant identity for a white-label email. Every field must already
/// be validated by the caller — <c>PrimaryColor</c>/<c>SecondaryColor</c>/<c>PrimaryForeground</c>
/// via hex validation with a safe fallback, <c>LogoUrl</c> via an https-only allowlist, and
/// <c>BrandName</c> via HTML-encoding — before it reaches this type. See
/// <c>UserSubscriptionPaymentEmailHandler</c>'s <c>SafeColor</c> / <c>SafeLogoUrl</c> / <c>Html</c>
/// helpers, which is the only current caller.
/// </summary>
public sealed record TenantBrandPalette(
    string PrimaryColor,
    string SecondaryColor,
    string PrimaryForeground,
    string? LogoUrl,
    string BrandName);

/// <summary>
/// Structural counterpart to <c>Core.Application.Emails.ScripeEmailTheme</c> for mail that must
/// carry ZERO SCRIPE identity — sent by a tenant to their own end user, who has never heard of
/// SCRIPE. Every color and every piece of identity comes from a <see cref="TenantBrandPalette"/>
/// instead of a compile-time brand.
///
/// This type duplicates — rather than reuses — <c>ScripeEmailTheme</c>'s table skeleton,
/// Outlook/Gmail-hardening head block and RTL table-direction plumbing. <c>ScripeEmailTheme.Page</c>
/// hardcodes <c>brandName="SCRIPE"</c> and the Signal Lime identity, and that file is owned
/// exclusively by another work package for the entire program, so this type cannot route through
/// it (or extract a shared base out of it) without either leaking SCRIPE branding into a
/// tenant-branded document or touching a file outside this package's ownership.
///
/// Rendering contract:
///   • Light canvas only — this document pairs with a printed PDF receipt, and most mail clients
///     print with backgrounds disabled, so a dark document would print as near-invisible text on
///     white paper (same rationale as <c>ScripeEmailTheme.EmailCanvas.Light</c>).
///   • Bulletproof table-based HTML: 600px max width, role="presentation", bgcolor attributes for
///     clients that ignore inline CSS, MSO conditional comments around the CTA (VML roundrect).
///   • RTL-aware: direction is emitted on every block-level table, never only on &lt;html&gt;,
///     because Gmail discards &lt;html&gt;/&lt;head&gt; and rewrites the body to a div.
///   • Every text value accepted here must already be HTML-encoded by the caller — same contract
///     as <c>ScripeEmailTheme.H()</c>. Encode a repeated value (e.g. brand name, used in the
///     header, the body copy and the footer copyright) once and reuse the same encoded string,
///     rather than re-encoding it at each call site.
/// </summary>
public static class TenantBrandedEmailTheme
{
    // 'Noto Sans Arabic' is required: Roboto/Helvetica Neue carry no Arabic, so Android and Linux
    // mail clients otherwise fall through to an unstyled generic sans for tenant/user names that
    // happen to be Arabic script, even while the rest of the document renders normally.
    private const string FontStack =
        "-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,'Noto Sans Arabic','Helvetica Neue',Arial,sans-serif";

    private const string PageBg = "#F1F5F9";
    private const string CardBg = "#FFFFFF";
    private const string PanelBg = "#F8FAFC";
    private const string PanelBorder = "#E2E8F0";
    private const string BorderColor = "#E5E7EB";
    private const string TextPrimary = "#111827";
    private const string TextSecondary = "#6B7280";
    private const string TextMuted = "#9CA3AF";

    private static string Dir(bool rtl) => rtl ? "rtl" : "ltr";

    private static string Start(bool rtl) => rtl ? "right" : "left";

    private static string End(bool rtl) => rtl ? "left" : "right";

    // ── Render-time minification — same purpose and shape as ScripeEmailTheme.Minify. ──
    // Conditional comments are load-bearing markup: stripping any part of "<!--[if …]>",
    // "<!--<![endif]-->" or the downlevel-revealed pair "<!--[if !mso]><!-- -->" either deletes
    // the Outlook VML button or comments out the non-Outlook button that follows it.
    private static readonly Regex CommentRx =
        new(@"(?<!\]>)<!--(?!\[if|<!\[endif)[\s\S]*?-->", RegexOptions.Compiled);

    private static readonly Regex IndentRx = new(@">\s*\n\s*<", RegexOptions.Compiled);

    private static string Minify(string html) =>
        IndentRx.Replace(CommentRx.Replace(html, string.Empty), "><").Trim();

    // ════════════════════════════════════════════════════════════════════════
    //  PAGE SHELL
    // ════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Wraps content in the full tenant-branded email document: single-canvas shell, tenant
    /// logo/wordmark header in the tenant's own colors, white content panel, and a footer that
    /// names only the tenant — never SCRIPE.
    /// </summary>
    public static string Page(
        TenantBrandPalette brand,
        string title,
        string tagline,
        string contentHtml,
        bool rtl = false,
        string? footerNote = null,
        string? preheader = null)
    {
        var lang = rtl ? "ar" : "en";
        var dir = Dir(rtl);
        var align = Start(rtl);
        var year = DateTime.UtcNow.Year;

        var logoHtml = !string.IsNullOrWhiteSpace(brand.LogoUrl)
            ? $"""
              <img src="{brand.LogoUrl}" alt="{brand.BrandName}" width="180" border="0" style="display:block;border:0;outline:none;max-height:48px;max-width:180px;margin:0 auto 16px;font-family:{FontStack};font-size:16px;font-weight:700;color:{brand.PrimaryForeground};" />
              """
            : $"""
              <div style="font-family:{FontStack};font-size:28px;font-weight:800;color:{brand.PrimaryForeground};letter-spacing:-1px;margin:0 0 16px;">{brand.BrandName}</div>
              """;

        var preheaderBlock = string.IsNullOrWhiteSpace(preheader)
            ? ""
            : $"""<div style="display:none;font-size:1px;line-height:1px;max-height:0;max-width:0;opacity:0;overflow:hidden;mso-hide:all;">{preheader}</div>""";

        var footerNoteBlock = string.IsNullOrWhiteSpace(footerNote)
            ? ""
            : $"""<p style="margin:0 0 6px;font-family:{FontStack};font-size:12px;line-height:18px;color:{TextSecondary};">{footerNote}</p>""";

        var document = $$"""
            <!DOCTYPE html>
            <html lang="{{lang}}" dir="{{dir}}" xmlns:v="urn:schemas-microsoft-com:vml" xmlns:o="urn:schemas-microsoft-com:office:office">
            <head>
              <meta charset="utf-8" />
              <meta name="viewport" content="width=device-width,initial-scale=1" />
              <meta http-equiv="X-UA-Compatible" content="IE=edge" />
              <meta name="color-scheme" content="light dark" />
              <meta name="supported-color-schemes" content="light dark" />
              <title>{{title}}</title>
              <!--[if gte mso 9]>
              <xml><o:OfficeDocumentSettings><o:AllowPNG/><o:PixelsPerInch>96</o:PixelsPerInch></o:OfficeDocumentSettings></xml>
              <![endif]-->
              <style>
                table { border-collapse:collapse; mso-table-lspace:0pt; mso-table-rspace:0pt; }
                img { border:0; outline:none; -ms-interpolation-mode:bicubic; display:block; }
                body { margin:0; padding:0; width:100% !important; -webkit-text-size-adjust:100%; -ms-text-size-adjust:100%; }
                a[x-apple-data-detectors] { color:inherit !important; text-decoration:none !important; font-size:inherit !important; font-family:inherit !important; font-weight:inherit !important; line-height:inherit !important; }
                u + #body a, #MessageViewBody a { color:inherit; text-decoration:none; }
                @media only screen and (max-width:600px) {
                  .tbe-page-td { padding:24px 8px !important; }
                  .tbe-hero { padding:36px 20px 28px !important; }
                  .tbe-body { padding:24px 20px !important; }
                  .tbe-card { padding:16px 14px !important; }
                }
              </style>
            </head>
            <body id="body" style="margin:0;padding:0;width:100%;background-color:{{PageBg}};-webkit-font-smoothing:antialiased;">
              {{preheaderBlock}}
              <table role="presentation" dir="{{dir}}" width="100%" cellpadding="0" cellspacing="0" border="0" bgcolor="{{PageBg}}" style="background-color:{{PageBg}};">
                <tr>
                  <td class="tbe-page-td" align="center" style="padding:40px 12px;background-color:{{PageBg}};">
                    <table role="presentation" dir="{{dir}}" width="600" cellpadding="0" cellspacing="0" border="0" style="width:600px;max-width:100%;">

                      <tr>
                        <td class="tbe-hero" align="center" bgcolor="{{brand.PrimaryColor}}" style="background:linear-gradient(135deg,{{brand.PrimaryColor}} 0%,{{brand.SecondaryColor}} 100%);background-color:{{brand.PrimaryColor}};border-radius:16px 16px 0 0;padding:48px 32px;">
                          {{logoHtml}}
                          <table role="presentation" cellpadding="0" cellspacing="0" border="0" align="center" style="margin:0 auto 16px;">
                            <tr>
                              <td width="64" height="64" align="center" valign="middle" style="width:64px;height:64px;background-color:rgba(255,255,255,0.18);border-radius:50%;font-family:Arial,sans-serif;font-size:26px;color:{{brand.PrimaryForeground}};">&#10003;</td>
                            </tr>
                          </table>
                          <h1 style="margin:0 0 6px;font-family:{{FontStack}};font-size:24px;line-height:30px;mso-line-height-rule:exactly;font-weight:700;color:{{brand.PrimaryForeground}};">{{title}}</h1>
                          <p style="margin:0;font-family:{{FontStack}};font-size:14px;line-height:20px;mso-line-height-rule:exactly;color:{{brand.PrimaryForeground}};">{{tagline}}</p>
                        </td>
                      </tr>

                      <tr>
                        <td class="tbe-body" dir="{{dir}}" bgcolor="{{CardBg}}" style="background-color:{{CardBg}};border-left:1px solid {{BorderColor}};border-right:1px solid {{BorderColor}};padding:36px 32px;font-family:{{FontStack}};font-size:15px;line-height:1.7;mso-line-height-rule:exactly;color:{{TextSecondary}};text-align:{{align}};">
                          {{contentHtml}}
                        </td>
                      </tr>

                      <tr>
                        <td bgcolor="{{PanelBg}}" style="background-color:{{PanelBg}};border:1px solid {{BorderColor}};border-top:none;border-radius:0 0 16px 16px;padding:20px 32px;text-align:center;">
                          {{footerNoteBlock}}
                          <p style="margin:0;font-family:{{FontStack}};font-size:11px;line-height:16px;color:{{TextMuted}};">&copy; {{year}} {{brand.BrandName}}. All rights reserved.</p>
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

    /// <summary>Standard body paragraph.</summary>
    public static string P(string html, bool rtl = false) =>
        $"""<p dir="{Dir(rtl)}" style="margin:0 0 24px;font-family:{FontStack};font-size:15px;line-height:1.7;color:{TextSecondary};text-align:{Start(rtl)};">{html}</p>""";

    /// <summary>Emphasized inline text in the primary text color.</summary>
    public static string Strong(string text) =>
        $"""<strong style="font-weight:700;color:{TextPrimary};">{text}</strong>""";

    /// <summary>
    /// Emphasized inline text carrying the tenant's own accent color. The caller supplies an
    /// already luminance-corrected color (a raw brand fill is not automatically legible as text
    /// on the white card — see <c>UserSubscriptionPaymentEmailHandler.TextOnLight</c>).
    /// </summary>
    public static string Em(string text, string accentTextColor) =>
        $"""<strong style="font-weight:700;color:{accentTextColor};">{text}</strong>""";

    /// <summary>
    /// Bulletproof CTA button in the tenant's own colors. The Word engine drops padding on an
    /// inline-block anchor, so the height comes from an exact line-height on a fixed width; the
    /// VML branch gives Outlook a fill it can actually render.
    /// </summary>
    public static string Button(string url, string label, TenantBrandPalette brand, bool rtl = false)
    {
        var w = Math.Max(200, label.Length * 10 + 84); // VML cannot auto-size
        const int arc = 25; // radius 12 / height 48 * 100

        return $"""
            <table role="presentation" dir="{Dir(rtl)}" cellpadding="0" cellspacing="0" border="0" align="center" style="margin:28px auto 4px;border-collapse:collapse;mso-table-lspace:0pt;mso-table-rspace:0pt;">
              <tr><td align="center">
                <!--[if mso]>
                <v:roundrect xmlns:v="urn:schemas-microsoft-com:vml"
                             xmlns:w="urn:schemas-microsoft-com:office:word"
                             href="{url}" arcsize="{arc}%"
                             style="height:48px;v-text-anchor:middle;width:{w}px;"
                             fillcolor="{brand.PrimaryColor}" strokecolor="{brand.PrimaryColor}">
                  <w:anchorlock/>
                  <center style="color:{brand.PrimaryForeground};font-family:Arial,sans-serif;font-size:15px;font-weight:bold;">{label}</center>
                </v:roundrect>
                <![endif]-->
                <!--[if !mso]><!-- -->
                <a href="{url}" style="background:linear-gradient(135deg,{brand.PrimaryColor},{brand.SecondaryColor});background-color:{brand.PrimaryColor};border-radius:10px;color:{brand.PrimaryForeground};display:inline-block;font-family:{FontStack};font-size:15px;font-weight:700;line-height:48px;text-align:center;text-decoration:none;width:{w}px;-webkit-text-size-adjust:none;mso-hide:all;">{label}</a>
                <!--<![endif]-->
              </td></tr>
            </table>
            """;
    }

    /// <summary>Flat card wrapping arbitrary inner HTML, with an optional accented heading.</summary>
    public static string Card(string innerHtml, string? heading = null, string? headingColor = null, bool rtl = false)
    {
        var headingHtml = string.IsNullOrWhiteSpace(heading)
            ? ""
            : $"""<div style="font-family:{FontStack};font-size:12px;font-weight:700;text-transform:uppercase;letter-spacing:1px;color:{headingColor ?? TextSecondary};padding:0 0 14px;text-align:{Start(rtl)};">{heading}</div>""";

        return $"""
            <table role="presentation" dir="{Dir(rtl)}" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin:0 0 24px;">
              <tr>
                <td class="tbe-card" bgcolor="{PanelBg}" style="background-color:{PanelBg};border:1px solid {PanelBorder};border-radius:12px;padding:24px;">
                  {headingHtml}{innerHtml}
                </td>
              </tr>
            </table>
            """;
    }

    /// <summary>Table wrapper for <see cref="Row"/> entries (place inside a <see cref="Card"/>).</summary>
    public static string Rows(params string[] rows) =>
        $"""<table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0">{string.Concat(rows)}</table>""";

    /// <summary>
    /// Label/value detail row. Pass <paramref name="isLast"/> on the final row to drop its rule —
    /// :last-child is unreliable in email clients.
    /// </summary>
    public static string Row(string label, string value, bool rtl = false, bool isLast = false)
    {
        var rule = isLast ? "" : $"border-bottom:1px solid {PanelBorder};";
        return $"""
            <tr>
              <td align="{Start(rtl)}" style="padding:10px 0;font-family:{FontStack};font-size:13px;line-height:20px;color:{TextSecondary};{rule}">{label}</td>
              <td align="{End(rtl)}" style="padding:10px 0;font-family:{FontStack};font-size:14px;font-weight:600;line-height:20px;color:{TextPrimary};{rule}">{value}</td>
            </tr>
            """;
    }

    /// <summary>Success-toned payment summary block (receipt number, amount, status badge, date).</summary>
    public static string PaymentSummary(string receiptLabel, string amountText, string badgeText, string dateText, bool rtl = false) =>
        $"""
        <table role="presentation" dir="{Dir(rtl)}" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin:0 0 24px;">
          <tr>
            <td bgcolor="#F0FDF4" style="background-color:#F0FDF4;border:1px solid #BBF7D0;border-radius:12px;padding:20px 24px;">
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0">
                <tr>
                  <td align="{Start(rtl)}" style="font-family:{FontStack};font-size:13px;font-weight:600;color:#166534;">{receiptLabel}</td>
                  <td align="{End(rtl)}" style="font-family:{FontStack};font-size:22px;font-weight:700;color:#166534;">{amountText}</td>
                </tr>
                <tr>
                  <td align="{Start(rtl)}" style="padding:8px 0 0;">
                    <span style="display:inline-block;background-color:#DCFCE7;color:#166534;padding:4px 12px;border-radius:20px;font-family:{FontStack};font-size:11px;font-weight:700;text-transform:uppercase;letter-spacing:0.4px;">{badgeText}</span>
                  </td>
                  <td align="{End(rtl)}" style="padding:8px 0 0;font-family:{FontStack};font-size:12px;color:#166534;">{dateText}</td>
                </tr>
              </table>
            </td>
          </tr>
        </table>
        """;

    /// <summary>Small informational notice band (e.g. "receipt attached").</summary>
    public static string Notice(string html, bool rtl = false) =>
        $"""
        <table role="presentation" dir="{Dir(rtl)}" width="100%" cellpadding="0" cellspacing="0" border="0">
          <tr>
            <td bgcolor="#EFF6FF" style="background-color:#EFF6FF;border:1px solid #BFDBFE;border-radius:8px;padding:12px 16px;text-align:center;">
              <p style="margin:0;font-family:{FontStack};font-size:12px;line-height:18px;color:#1E40AF;">{html}</p>
            </td>
          </tr>
        </table>
        """;
}
