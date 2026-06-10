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
/// SCRIPE email design system — the single source of truth for all transactional
/// email visuals. Extracted from the official brand identity:
///   • Deep-space black canvas with glassy dark panels
///   • Neon violet → indigo → electric-blue gradient (#A855F7 → #7C3AED → #4F46E5 → #3B82F6)
///   • Silver wordmark, soft glow accents
///
/// All components are bulletproof table-based HTML with fully inline CSS:
///   • Gradients always declare a solid bgcolor fallback (Outlook desktop ignores
///     background-image and falls back to the solid color)
///   • Max width 600px, role="presentation" tables, no flexbox/grid
///   • RTL-aware (Arabic) via the rtl flags
/// </summary>
public static class ScripeEmailTheme
{
    // ── Brand palette ──
    public const string PageBg = "#05050C";
    public const string PanelBg = "#0E0E1C";
    public const string PanelBorder = "#232342";
    public const string CardBg = "#15152B";
    public const string CardBorder = "#2B2B4D";
    public const string TextPrimary = "#F2F2FB";
    public const string TextBody = "#C3C3DC";
    public const string TextMuted = "#7E7EA3";
    public const string TextFaint = "#55557A";
    public const string Purple = "#A855F7";
    public const string Violet = "#8B5CF6";
    public const string VioletDeep = "#6D28D9";
    public const string VioletSolid = "#7C3AED";
    public const string Indigo = "#4F46E5";
    public const string Blue = "#3B82F6";
    public const string VioletSoft = "#C4B5FD";

    public const string FontStack =
        "'Segoe UI',-apple-system,BlinkMacSystemFont,Roboto,'Helvetica Neue',Arial,sans-serif";

    /// <summary>Brand gradient used for the accent bar and brand buttons.</summary>
    public const string BrandGradient =
        "linear-gradient(135deg,#A855F7 0%,#7C3AED 45%,#4F46E5 75%,#3B82F6 100%)";

    private const string BarGradient =
        "linear-gradient(90deg,#A855F7 0%,#7C3AED 35%,#4F46E5 70%,#3B82F6 100%)";

    // ── Tone palettes: (solid, gradient, softText, softBg, softBorder) ──
    private static (string Solid, string Gradient, string Text, string Bg, string Border) Tone(
        EmailTone tone
    ) =>
        tone switch
        {
            EmailTone.Success => (
                "#10B981",
                "linear-gradient(135deg,#34D399,#059669)",
                "#34D399",
                "#0C2A20",
                "#1C4D3A"
            ),
            EmailTone.Warning => (
                "#F59E0B",
                "linear-gradient(135deg,#FBBF24,#D97706)",
                "#FBBF24",
                "#2B200C",
                "#57401A"
            ),
            EmailTone.Danger => (
                "#EF4444",
                "linear-gradient(135deg,#F87171,#DC2626)",
                "#F87171",
                "#2B1214",
                "#5A2328"
            ),
            EmailTone.Info => (
                "#3B82F6",
                "linear-gradient(135deg,#60A5FA,#2563EB)",
                "#60A5FA",
                "#0E1B33",
                "#1E3A66"
            ),
            _ => (VioletSolid, BrandGradient, VioletSoft, "#1B1535", "#3D2E6B"),
        };

    // ════════════════════════════════════════════════════════════════════════
    //  PAGE SHELL
    // ════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Wraps content in the full branded email document: dark canvas, logo header,
    /// neon gradient accent bar, glassy panel, branded footer.
    /// </summary>
    /// <param name="title">Hero headline shown at the top of the panel.</param>
    /// <param name="tagline">Short muted line under the headline.</param>
    /// <param name="contentHtml">Inner HTML (use the other theme components).</param>
    /// <param name="logoUrl">Absolute URL of the SCRIPE logo; falls back to the wordmark when empty.</param>
    /// <param name="rtl">Right-to-left layout (Arabic).</param>
    /// <param name="footerNote">First footer line; defaults to the automated-message note.</param>
    /// <param name="preheader">Hidden preview text shown in inbox list views.</param>
    /// <param name="brandName">Brand shown in wordmark + footer (defaults to SCRIPE).</param>
    public static string Page(
        string title,
        string tagline,
        string contentHtml,
        string? logoUrl = null,
        bool rtl = false,
        string? footerNote = null,
        string? preheader = null,
        string brandName = "SCRIPE"
    )
    {
        var lang = rtl ? "ar" : "en";
        var dir = rtl ? "rtl" : "ltr";
        var align = rtl ? "right" : "left";
        var year = DateTime.UtcNow.Year;
        var note = footerNote
            ?? (rtl
                ? "هذه رسالة آلية — يرجى عدم الرد عليها مباشرة."
                : "This is an automated message — please do not reply directly to this email.");
        var rights = rtl ? "جميع الحقوق محفوظة." : "All rights reserved.";

        var logoBlock = !string.IsNullOrWhiteSpace(logoUrl)
            ? $"""
              <img src="{logoUrl}" width="72" height="72" alt="{brandName}" style="display:block;border:0;outline:none;border-radius:18px;" />
              <div style="font-family:{FontStack};font-size:14px;font-weight:700;letter-spacing:6px;color:#E8E8F8;padding:14px 0 0 6px;">{brandName}</div>
              """
            : $"""
              <div style="font-family:{FontStack};font-size:26px;font-weight:800;letter-spacing:8px;color:#E8E8F8;padding-left:8px;">{brandName}</div>
              <div style="font-family:{FontStack};font-size:11px;font-weight:600;letter-spacing:3px;color:{Violet};padding:6px 0 0 3px;">&#9670;</div>
              """;

        var preheaderBlock = string.IsNullOrWhiteSpace(preheader)
            ? ""
            : $"""<div style="display:none;font-size:1px;line-height:1px;max-height:0;max-width:0;opacity:0;overflow:hidden;mso-hide:all;">{preheader}</div>""";

        return $"""
            <!DOCTYPE html>
            <html lang="{lang}" dir="{dir}">
            <head>
              <meta charset="utf-8" />
              <meta name="viewport" content="width=device-width,initial-scale=1.0" />
              <meta name="color-scheme" content="dark" />
              <meta name="supported-color-schemes" content="dark" />
              <title>{title}</title>
            </head>
            <body style="margin:0;padding:0;background-color:{PageBg};-webkit-font-smoothing:antialiased;">
              {preheaderBlock}
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" bgcolor="{PageBg}" style="background-color:{PageBg};">
                <tr>
                  <td align="center" style="padding:44px 12px;">
                    <table role="presentation" width="600" cellpadding="0" cellspacing="0" border="0" style="width:600px;max-width:100%;">

                      <!-- ── Logo header ── -->
                      <tr>
                        <td align="center" style="padding:0 0 26px;">
                          {logoBlock}
                        </td>
                      </tr>

                      <!-- ── Panel ── -->
                      <tr>
                        <td bgcolor="{PanelBg}" style="background-color:{PanelBg};border:1px solid {PanelBorder};border-radius:18px;">
                          <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0">
                            <!-- neon accent bar -->
                            <tr>
                              <td height="4" bgcolor="{VioletSolid}" style="height:4px;line-height:4px;font-size:1px;background-color:{VioletSolid};background-image:{BarGradient};border-radius:18px 18px 0 0;">&nbsp;</td>
                            </tr>
                            <!-- hero -->
                            <tr>
                              <td align="center" style="padding:40px 40px 4px;">
                                <h1 style="margin:0 0 10px;font-family:{FontStack};font-size:25px;line-height:1.3;font-weight:700;color:{TextPrimary};letter-spacing:-0.3px;">{title}</h1>
                                <p style="margin:0;font-family:{FontStack};font-size:14px;line-height:1.6;color:{TextMuted};">{tagline}</p>
                              </td>
                            </tr>
                            <!-- content -->
                            <tr>
                              <td style="padding:26px 40px 40px;font-family:{FontStack};font-size:15px;line-height:1.7;color:{TextBody};text-align:{align};">
                                {contentHtml}
                              </td>
                            </tr>
                          </table>
                        </td>
                      </tr>

                      <!-- ── Footer ── -->
                      <tr>
                        <td align="center" style="padding:28px 24px 0;">
                          <p style="margin:0 0 8px;font-family:{FontStack};font-size:12px;line-height:1.6;color:{TextMuted};">{note}</p>
                          <p style="margin:0;font-family:{FontStack};font-size:11px;color:{TextFaint};">&copy; {year} {brandName}. {rights}</p>
                        </td>
                      </tr>

                    </table>
                  </td>
                </tr>
              </table>
            </body>
            </html>
            """;
    }

    // ════════════════════════════════════════════════════════════════════════
    //  COMPONENTS
    // ════════════════════════════════════════════════════════════════════════

    /// <summary>Standard paragraph.</summary>
    public static string P(string html) =>
        $"""<p style="margin:0 0 16px;font-family:{FontStack};font-size:15px;line-height:1.7;color:{TextBody};">{html}</p>""";

    /// <summary>Small muted footnote paragraph (centered).</summary>
    public static string Muted(string html) =>
        $"""<p style="margin:16px 0 0;font-family:{FontStack};font-size:13px;line-height:1.6;color:{TextMuted};text-align:center;">{html}</p>""";

    /// <summary>Emphasized inline text in brand violet.</summary>
    public static string Em(string text) =>
        $"""<strong style="color:{VioletSoft};">{text}</strong>""";

    /// <summary>Emphasized inline text in white.</summary>
    public static string Strong(string text) =>
        $"""<strong style="color:{TextPrimary};">{text}</strong>""";

    /// <summary>Bulletproof CTA button with gradient + solid fallback.</summary>
    public static string Button(string url, string label, EmailTone tone = EmailTone.Brand)
    {
        var (solid, gradient, _, _, _) = Tone(tone);
        return $"""
            <table role="presentation" cellpadding="0" cellspacing="0" border="0" align="center" style="margin:26px auto;">
              <tr>
                <td align="center" bgcolor="{solid}" style="background-color:{solid};background-image:{gradient};border-radius:12px;">
                  <a href="{url}" style="display:inline-block;padding:14px 42px;font-family:{FontStack};font-size:15px;font-weight:700;color:#FFFFFF;text-decoration:none;letter-spacing:0.3px;">{label}</a>
                </td>
              </tr>
            </table>
            """;
    }

    /// <summary>Large glowing one-time code display (OTP / verification codes).</summary>
    public static string CodeBox(string code) =>
        $"""
        <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin:26px 0;">
          <tr>
            <td align="center" bgcolor="{CardBg}" style="background-color:{CardBg};border:1px solid {VioletDeep};border-radius:14px;padding:26px 16px;">
              <span style="font-family:'Courier New',Courier,monospace;font-size:36px;font-weight:700;letter-spacing:12px;color:{VioletSoft};">{code}</span>
            </td>
          </tr>
        </table>
        """;

    /// <summary>Glassy dark card wrapping arbitrary inner HTML.</summary>
    public static string Card(string innerHtml, string? heading = null, bool rtl = false)
    {
        var headingHtml = string.IsNullOrWhiteSpace(heading)
            ? ""
            : $"""<div style="font-family:{FontStack};font-size:12px;font-weight:700;letter-spacing:1.5px;text-transform:uppercase;color:{Violet};padding:0 0 14px;text-align:{(rtl ? "right" : "left")};">{heading}</div>""";
        return $"""
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin:20px 0;">
              <tr>
                <td bgcolor="{CardBg}" style="background-color:{CardBg};border:1px solid {CardBorder};border-radius:14px;padding:22px 24px;">
                  {headingHtml}{innerHtml}
                </td>
              </tr>
            </table>
            """;
    }

    /// <summary>Table wrapper for <see cref="Row"/> entries (place inside a Card).</summary>
    public static string Rows(params string[] rows) =>
        $"""<table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0">{string.Concat(rows)}</table>""";

    /// <summary>Label/value detail row. Highlight renders the value in brand violet, larger.</summary>
    public static string Row(string label, string value, bool highlight = false, bool rtl = false)
    {
        var labelAlign = rtl ? "right" : "left";
        var valueAlign = rtl ? "left" : "right";
        var valueStyle = highlight
            ? $"font-family:{FontStack};font-size:18px;font-weight:700;color:{VioletSoft};"
            : $"font-family:{FontStack};font-size:14px;font-weight:600;color:{TextPrimary};";
        return $"""
            <tr>
              <td align="{labelAlign}" style="padding:9px 0;font-family:{FontStack};font-size:13px;color:{TextMuted};border-bottom:1px solid {PanelBorder};">{label}</td>
              <td align="{valueAlign}" style="padding:9px 0;{valueStyle}border-bottom:1px solid {PanelBorder};">{value}</td>
            </tr>
            """;
    }

    /// <summary>Toned callout strip (security notes, warnings, urgent notices).</summary>
    public static string Callout(string html, EmailTone tone = EmailTone.Brand, bool rtl = false)
    {
        var (solid, _, text, bg, border) = Tone(tone);
        var side = rtl ? "border-right" : "border-left";
        return $"""
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin:20px 0;">
              <tr>
                <td bgcolor="{bg}" style="background-color:{bg};border:1px solid {border};{side}:4px solid {solid};border-radius:10px;padding:14px 18px;font-family:{FontStack};font-size:13px;line-height:1.6;color:{text};text-align:{(rtl ? "right" : "left")};">{html}</td>
              </tr>
            </table>
            """;
    }

    /// <summary>Small status pill (e.g. PAID, EXPIRING).</summary>
    public static string Badge(string text, EmailTone tone = EmailTone.Brand)
    {
        var (_, _, color, bg, border) = Tone(tone);
        return $"""<span style="display:inline-block;background-color:{bg};border:1px solid {border};color:{color};padding:4px 14px;border-radius:20px;font-family:{FontStack};font-size:11px;font-weight:700;letter-spacing:0.8px;text-transform:uppercase;">{text}</span>""";
    }

    /// <summary>"Button not working?" fallback link card.</summary>
    public static string LinkFallback(string url, bool rtl = false)
    {
        var hint = rtl
            ? "إذا لم يعمل الزر، انسخ هذا الرابط والصقه في متصفحك:"
            : "If the button doesn't work, copy and paste this link into your browser:";
        return Card(
            $"""
            <p style="margin:0 0 6px;font-family:{FontStack};font-size:12px;color:{TextMuted};">{hint}</p>
            <a href="{url}" style="font-family:{FontStack};font-size:12px;color:{Violet};text-decoration:none;word-break:break-all;">{url}</a>
            """,
            rtl: rtl
        );
    }

    /// <summary>Numbered onboarding/step list with gradient number chips.</summary>
    public static string Steps(params (string Title, string Description)[] steps)
    {
        var rows = string.Concat(
            steps.Select(
                (s, i) =>
                    $"""
                    <tr>
                      <td valign="top" width="36" style="padding:9px 12px 9px 0;">
                        <table role="presentation" cellpadding="0" cellspacing="0" border="0"><tr>
                          <td align="center" bgcolor="{VioletSolid}" width="26" height="26" style="background-color:{VioletSolid};background-image:{BrandGradient};border-radius:50%;font-family:{FontStack};font-size:12px;font-weight:700;color:#FFFFFF;line-height:26px;">{i + 1}</td>
                        </tr></table>
                      </td>
                      <td valign="top" style="padding:9px 0;font-family:{FontStack};font-size:14px;line-height:1.6;color:{TextBody};">
                        <strong style="color:{TextPrimary};">{s.Title}</strong> — {s.Description}
                      </td>
                    </tr>
                    """
            )
        );
        return Card(
            $"""<table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0">{rows}</table>"""
        );
    }

    /// <summary>Equal-width metric tiles (analytics / report emails). Max 3 per row.</summary>
    public static string Metrics(params (string Value, string Label, EmailTone Tone)[] metrics)
    {
        var width = 100 / Math.Max(metrics.Length, 1);
        var cells = string.Concat(
            metrics.Select(m =>
            {
                var (_, _, color, bg, border) = Tone(m.Tone);
                return $"""
                    <td width="{width}%" style="padding:0 6px;">
                      <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0">
                        <tr>
                          <td align="center" bgcolor="{bg}" style="background-color:{bg};border:1px solid {border};border-radius:12px;padding:18px 8px;">
                            <div style="font-family:{FontStack};font-size:24px;font-weight:700;color:{color};">{m.Value}</div>
                            <div style="font-family:{FontStack};font-size:11px;font-weight:600;letter-spacing:0.5px;text-transform:uppercase;color:{TextMuted};padding-top:6px;">{m.Label}</div>
                          </td>
                        </tr>
                      </table>
                    </td>
                    """;
            })
        );
        return $"""
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin:20px 0;">
              <tr>{cells}</tr>
            </table>
            """;
    }

    /// <summary>
    /// Builds the absolute SCRIPE logo URL served by the frontend
    /// (<c>{frontendBaseUrl}/app-logo.png</c>). Returns null when no base URL is available.
    /// </summary>
    public static string? LogoUrl(string? frontendBaseUrl) =>
        string.IsNullOrWhiteSpace(frontendBaseUrl)
            ? null
            : $"{frontendBaseUrl.TrimEnd('/')}/app-logo.png";
}
