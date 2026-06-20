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
    // ── Brand palette (Default: Light Mode fallback for email client compatibility) ──
    public const string PageBg = "#F4F2F7"; // Soft lavender-tinted off-white
    public const string PanelBg = "#FFFFFF"; // Pure white panel
    public const string PanelBorder = "#E8E0F0"; // Subtle purple-tinted border
    public const string CardBg = "#F9F7FC"; // Very light purple-tint card
    public const string CardBorder = "#E2DAF0"; // Light purple border
    public const string TextPrimary = "#1A1035"; // Deep purple-black
    public const string TextBody = "#4A4260"; // Warm dark purple-gray
    public const string TextMuted = "#8E86A5"; // Mid-tone muted
    public const string TextFaint = "#B8B0CC"; // Light muted
    public const string VioletSoft = "#6D28D9"; // Deep violet for contrast on light background

    // ── Dark Mode overrides (prefers-color-scheme: dark) ──
    public const string DarkPageBg = "#05050C";
    public const string DarkPanelBg = "#0E0E1C";
    public const string DarkPanelBorder = "#232342";
    public const string DarkCardBg = "#15152B";
    public const string DarkCardBorder = "#2B2B4D";
    public const string DarkTextPrimary = "#F2F2FB";
    public const string DarkTextBody = "#C3C3DC";
    public const string DarkTextMuted = "#7E7EA3";
    public const string DarkTextFaint = "#55557A";
    public const string DarkVioletSoft = "#C4B5FD";

    // ── Shared brand accent colors ──
    public const string Purple = "#A855F7";
    public const string Violet = "#8B5CF6";
    public const string VioletDeep = "#6D28D9";
    public const string VioletSolid = "#7C3AED";
    public const string Indigo = "#4F46E5";
    public const string Blue = "#3B82F6";

    public const string FontStack =
        "'Segoe UI',-apple-system,BlinkMacSystemFont,Roboto,'Helvetica Neue',Arial,sans-serif";

    /// <summary>Brand gradient used for the accent bar and brand buttons.</summary>
    public const string BrandGradient =
        "linear-gradient(135deg,#A855F7 0%,#7C3AED 45%,#4F46E5 75%,#3B82F6 100%)";

    private const string BarGradient =
        "linear-gradient(90deg,#A855F7 0%,#7C3AED 35%,#4F46E5 70%,#3B82F6 100%)";

    // ── Tone class suffix helper ──
    private static string ToneClass(EmailTone tone) =>
        tone switch
        {
            EmailTone.Success => "success",
            EmailTone.Warning => "warning",
            EmailTone.Danger => "danger",
            EmailTone.Info => "info",
            _ => "brand"
        };

    // ── Tone palettes: (solid, gradient, softText, softBg, softBorder) ──
    private static (string Solid, string Gradient, string Text, string Bg, string Border) Tone(
        EmailTone tone
    ) =>
        tone switch
        {
            EmailTone.Success => (
                "#10B981",
                "linear-gradient(135deg,#34D399,#059669)",
                "#065F46", // Dark green for contrast on light background
                "#E6F4EA", // Light pastel green bg
                "#A7F3D0"  // Pastel green border
            ),
            EmailTone.Warning => (
                "#F59E0B",
                "linear-gradient(135deg,#FBBF24,#D97706)",
                "#92400E", // Dark amber for contrast on light background
                "#FEF3C7", // Light pastel yellow bg
                "#FDE68A"  // Pastel amber border
            ),
            EmailTone.Danger => (
                "#EF4444",
                "linear-gradient(135deg,#F87171,#DC2626)",
                "#991B1B", // Dark red for contrast on light background
                "#FEE2E2", // Light pastel red bg
                "#FCA5A5"  // Pastel red border
            ),
            EmailTone.Info => (
                "#3B82F6",
                "linear-gradient(135deg,#60A5FA,#2563EB)",
                "#1E40AF", // Dark blue for contrast on light background
                "#EFF6FF", // Light pastel blue bg
                "#BFDBFE"  // Pastel blue border
            ),
            _ => (
                VioletSolid,
                BrandGradient,
                "#6D28D9", // Deep violet for contrast on light background
                "#F5F3FF", // Light violet bg
                "#DDD6FE"  // Pastel violet border
            ),
        };

    // ════════════════════════════════════════════════════════════════════════
    //  PAGE SHELL
    // ════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Wraps content in the full branded email document: adaptive light/dark canvas, logo header,
    /// neon gradient accent bar, glassy panel, branded footer.
    /// </summary>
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
              <img src="{logoUrl}" width="72" height="72" alt="{brandName}" class="scripe-logo" style="display:block;border:1px solid {PanelBorder};outline:none;border-radius:18px;background-color:{DarkPanelBg};box-shadow:0 4px 12px rgba(26,16,53,0.06);" />
              <div class="scripe-logo-text" style="font-family:{FontStack};font-size:14px;font-weight:700;letter-spacing:6px;color:{TextPrimary};padding:14px 0 0 6px;">{brandName}</div>
              """
            : $"""
              <div class="scripe-logo-text" style="font-family:{FontStack};font-size:26px;font-weight:800;letter-spacing:8px;color:{TextPrimary};padding-left:8px;">{brandName}</div>
              <div style="font-family:{FontStack};font-size:11px;font-weight:600;letter-spacing:3px;color:{Violet};padding:6px 0 0 3px;">&#9670;</div>
              """;

        var preheaderBlock = string.IsNullOrWhiteSpace(preheader)
            ? ""
            : $"""<div style="display:none;font-size:1px;line-height:1px;max-height:0;max-width:0;opacity:0;overflow:hidden;mso-hide:all;">{preheader}</div>""";

        return $$"""
            <!DOCTYPE html>
            <html lang="{{lang}}" dir="{{dir}}">
            <head>
              <meta charset="utf-8" />
              <meta name="viewport" content="width=device-width,initial-scale=1.0" />
              <meta name="color-scheme" content="light dark" />
              <meta name="supported-color-schemes" content="light dark" />
              <title>{{title}}</title>
              <style>
                :root {
                  color-scheme: light dark;
                  supported-color-schemes: light dark;
                }
                @media (prefers-color-scheme: dark) {
                  body, .scripe-page-bg {
                    background-color: {{DarkPageBg}} !important;
                  }
                  .scripe-panel {
                    background-color: {{DarkPanelBg}} !important;
                    border: 1px solid {{DarkPanelBorder}} !important;
                  }
                  .scripe-card {
                    background-color: {{DarkCardBg}} !important;
                    border: 1px solid {{DarkCardBorder}} !important;
                  }
                  .scripe-text-primary {
                    color: {{DarkTextPrimary}} !important;
                  }
                  .scripe-text-body {
                    color: {{DarkTextBody}} !important;
                  }
                  .scripe-text-muted {
                    color: {{DarkTextMuted}} !important;
                  }
                  .scripe-text-faint {
                    color: {{DarkTextFaint}} !important;
                  }
                  .scripe-logo-text {
                    color: #E8E8F8 !important;
                  }
                  .scripe-logo {
                    border-color: {{DarkPanelBorder}} !important;
                    box-shadow: none !important;
                  }
                  .scripe-row-td {
                    border-bottom: 1px solid {{DarkPanelBorder}} !important;
                  }
                  .scripe-codebox {
                    background-color: {{DarkCardBg}} !important;
                    border-color: {{VioletDeep}} !important;
                  }
                  .scripe-codebox-text {
                    color: {{DarkVioletSoft}} !important;
                  }
                  .scripe-em {
                    color: {{DarkVioletSoft}} !important;
                  }
                  .scripe-strong {
                    color: {{DarkTextPrimary}} !important;
                  }
                  
                  /* Tone-specific dark mode overrides */
                  .scripe-tone-success-bg {
                    background-color: #0C2A20 !important;
                    border: 1px solid #1C4D3A !important;
                  }
                  .scripe-tone-success-text {
                    color: #34D399 !important;
                  }
                  
                  .scripe-tone-warning-bg {
                    background-color: #2B200C !important;
                    border: 1px solid #57401A !important;
                  }
                  .scripe-tone-warning-text {
                    color: #FBBF24 !important;
                  }
                  
                  .scripe-tone-danger-bg {
                    background-color: #2B1214 !important;
                    border: 1px solid #5A2328 !important;
                  }
                  .scripe-tone-danger-text {
                    color: #F87171 !important;
                  }
                  
                  .scripe-tone-info-bg {
                    background-color: #0E1B33 !important;
                    border: 1px solid #1E3A66 !important;
                  }
                  .scripe-tone-info-text {
                    color: #60A5FA !important;
                  }
                  
                  .scripe-tone-brand-bg {
                    background-color: #1B1535 !important;
                    border: 1px solid #3D2E6B !important;
                  }
                  .scripe-tone-brand-text {
                    color: #C4B5FD !important;
                  }
                }
                
                @media only screen and (max-width: 600px) {
                  .scripe-page-td {
                    padding: 20px 8px !important;
                  }
                  .scripe-panel-hero {
                    padding: 24px 16px 4px !important;
                  }
                  .scripe-panel-content {
                    padding: 16px 16px 24px !important;
                  }
                  .scripe-card {
                    padding: 16px 14px !important;
                  }
                  .scripe-metric-cell {
                    display: block !important;
                    width: 100% !important;
                    padding: 0 0 12px 0 !important;
                  }
                  .scripe-metric-cell-last {
                    padding-bottom: 0 !important;
                  }
                  .scripe-logo {
                    width: 56px !important;
                    height: 56px !important;
                    border-radius: 12px !important;
                  }
                  .scripe-logo-text {
                    font-size: 12px !important;
                    letter-spacing: 4px !important;
                  }
                  .scripe-step-num-td {
                    padding-right: 8px !important;
                    padding-left: 0 !important;
                  }
                  html[dir="rtl"] .scripe-step-num-td {
                    padding-left: 8px !important;
                    padding-right: 0 !important;
                  }
                }
              </style>
            </head>
            <body class="scripe-page-bg" style="margin:0;padding:0;background-color:{{PageBg}};-webkit-font-smoothing:antialiased;">
              {{preheaderBlock}}
              <table role="presentation" class="scripe-page-bg" width="100%" cellpadding="0" cellspacing="0" border="0" bgcolor="{{PageBg}}" style="background-color:{{PageBg}};">
                <tr>
                  <td class="scripe-page-td" align="center" style="padding:44px 12px;">
                    <table role="presentation" width="600" cellpadding="0" cellspacing="0" border="0" style="width:600px;max-width:100%;">

                      <!-- ── Logo header ── -->
                      <tr>
                        <td align="center" style="padding:0 0 26px;">
                          {{logoBlock}}
                        </td>
                      </tr>

                      <!-- ── Panel ── -->
                      <tr>
                        <td class="scripe-panel" bgcolor="{{PanelBg}}" style="background-color:{{PanelBg}};border:1px solid {{PanelBorder}};border-radius:18px;">
                          <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0">
                            <!-- neon accent bar -->
                            <tr>
                              <td height="4" bgcolor="{{VioletSolid}}" style="height:4px;line-height:4px;font-size:1px;background-color:{{VioletSolid}};background-image:{{BarGradient}};border-radius:18px 18px 0 0;">&nbsp;</td>
                            </tr>
                            <!-- hero -->
                            <tr>
                              <td class="scripe-panel-hero" align="center" style="padding:40px 40px 4px;">
                                <h1 class="scripe-text-primary" style="margin:0 0 10px;font-family:{{FontStack}};font-size:25px;line-height:1.3;font-weight:700;color:{{TextPrimary}};letter-spacing:-0.3px;">{{title}}</h1>
                                <p class="scripe-text-muted" style="margin:0;font-family:{{FontStack}};font-size:14px;line-height:1.6;color:{{TextMuted}};">{{tagline}}</p>
                              </td>
                            </tr>
                            <!-- content -->
                            <tr>
                              <td class="scripe-panel-content scripe-text-body" style="padding:26px 40px 40px;font-family:{{FontStack}};font-size:15px;line-height:1.7;color:{{TextBody}};text-align:{{align}};">
                                {{contentHtml}}
                              </td>
                            </tr>
                          </table>
                        </td>
                      </tr>

                      <!-- ── Footer ── -->
                      <tr>
                        <td align="center" style="padding:28px 24px 0;">
                          <p class="scripe-text-muted" style="margin:0 0 8px;font-family:{{FontStack}};font-size:12px;line-height:1.6;color:{{TextMuted}};">{{note}}</p>
                          <p class="scripe-text-faint" style="margin:0;font-family:{{FontStack}};font-size:11px;color:{{TextFaint}};">&copy; {{year}} {{brandName}}. {{rights}}</p>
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
        $"""<p class="scripe-text-body" style="margin:0 0 16px;font-family:{FontStack};font-size:15px;line-height:1.7;color:{TextBody};">{html}</p>""";

    /// <summary>Small muted footnote paragraph (centered).</summary>
    public static string Muted(string html) =>
        $"""<p class="scripe-text-muted" style="margin:16px 0 0;font-family:{FontStack};font-size:13px;line-height:1.6;color:{TextMuted};text-align:center;">{html}</p>""";

    /// <summary>Emphasized inline text in brand violet.</summary>
    public static string Em(string text) =>
        $"""<strong class="scripe-em" style="color:{VioletSoft};">{text}</strong>""";

    /// <summary>Emphasized inline text in primary text color.</summary>
    public static string Strong(string text) =>
        $"""<strong class="scripe-strong" style="color:{TextPrimary};">{text}</strong>""";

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
            <td class="scripe-codebox" align="center" bgcolor="{CardBg}" style="background-color:{CardBg};border:1px solid {VioletDeep};border-radius:14px;padding:26px 16px;">
              <span class="scripe-codebox-text" style="font-family:'Courier New',Courier,monospace;font-size:36px;font-weight:700;letter-spacing:12px;color:{VioletSoft};">{code}</span>
            </td>
          </tr>
        </table>
        """;

    /// <summary>Glassy card wrapping arbitrary inner HTML.</summary>
    public static string Card(string innerHtml, string? heading = null, bool rtl = false)
    {
        var headingHtml = string.IsNullOrWhiteSpace(heading)
            ? ""
            : $"""<div style="font-family:{FontStack};font-size:12px;font-weight:700;letter-spacing:1.5px;text-transform:uppercase;color:{Violet};padding:0 0 14px;text-align:{(rtl ? "right" : "left")};">{heading}</div>""";
        return $"""
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin:20px 0;">
              <tr>
                <td class="scripe-card" bgcolor="{CardBg}" style="background-color:{CardBg};border:1px solid {CardBorder};border-radius:14px;padding:22px 24px;">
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
        var valueClass = highlight ? "scripe-em" : "scripe-text-primary";
        return $"""
            <tr>
              <td class="scripe-text-muted scripe-row-td" align="{labelAlign}" style="padding:9px 0;font-family:{FontStack};font-size:13px;color:{TextMuted};border-bottom:1px solid {PanelBorder};">{label}</td>
              <td class="{valueClass} scripe-row-td" align="{valueAlign}" style="padding:9px 0;{valueStyle}border-bottom:1px solid {PanelBorder};">{value}</td>
            </tr>
            """;
    }

    /// <summary>Toned callout strip (security notes, warnings, urgent notices).</summary>
    public static string Callout(string html, EmailTone tone = EmailTone.Brand, bool rtl = false)
    {
        var (solid, _, text, bg, border) = Tone(tone);
        var side = rtl ? "border-right" : "border-left";
        var toneSuffix = ToneClass(tone);
        return $"""
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin:20px 0;">
              <tr>
                <td class="scripe-tone-{toneSuffix}-bg scripe-tone-{toneSuffix}-text" bgcolor="{bg}" style="background-color:{bg};border:1px solid {border};{side}:4px solid {solid};border-radius:10px;padding:14px 18px;font-family:{FontStack};font-size:13px;line-height:1.6;color:{text};text-align:{(rtl ? "right" : "left")};">{html}</td>
              </tr>
            </table>
            """;
    }

    /// <summary>Small status pill (e.g. PAID, EXPIRING).</summary>
    public static string Badge(string text, EmailTone tone = EmailTone.Brand)
    {
        var (_, _, color, bg, border) = Tone(tone);
        var toneSuffix = ToneClass(tone);
        return $"""<span class="scripe-tone-{toneSuffix}-bg scripe-tone-{toneSuffix}-text" style="display:inline-block;background-color:{bg};border:1px solid {border};color:{color};padding:4px 14px;border-radius:20px;font-family:{FontStack};font-size:11px;font-weight:700;letter-spacing:0.8px;text-transform:uppercase;">{text}</span>""";
    }

    /// <summary>"Button not working?" fallback link card.</summary>
    public static string LinkFallback(string url, bool rtl = false)
    {
        var hint = rtl
            ? "إذا لم يعمل الزر، انسخ هذا الرابط والصقه في متصفحك:"
            : "If the button doesn't work, copy and paste this link into your browser:";
        return Card(
            $"""
            <p class="scripe-text-muted" style="margin:0 0 6px;font-family:{FontStack};font-size:12px;color:{TextMuted};">{hint}</p>
            <a href="{url}" style="font-family:{FontStack};font-size:12px;color:{Violet};text-decoration:none;word-break:break-all;">{url}</a>
            """,
            rtl: rtl
        );
    }

    /// <summary>Numbered onboarding/step list with gradient number chips.</summary>
    public static string Steps(params (string Title, string Description)[] steps) => Steps(false, steps);

    /// <summary>Numbered onboarding/step list with gradient number chips (supports optional RTL).</summary>
    public static string Steps(bool rtl, params (string Title, string Description)[] steps)
    {
        var numPadding = rtl ? "9px 0 9px 12px" : "9px 12px 9px 0";
        var rows = string.Concat(
            steps.Select(
                (s, i) =>
                {
                    var numTd = $"""
                      <td class="scripe-step-num-td" valign="top" width="36" style="padding:{numPadding};">
                        <table role="presentation" cellpadding="0" cellspacing="0" border="0"><tr>
                          <td align="center" bgcolor="{VioletSolid}" width="26" height="26" style="background-color:{VioletSolid};background-image:{BrandGradient};border-radius:50%;font-family:{FontStack};font-size:12px;font-weight:700;color:#FFFFFF;line-height:26px;">{i + 1}</td>
                        </tr></table>
                      </td>
                    """;
                    var textTd = $"""
                      <td class="scripe-step-text-td scripe-text-body" valign="top" style="padding:9px 0;font-family:{FontStack};font-size:14px;line-height:1.6;color:{TextBody};text-align:{(rtl ? "right" : "left")};">
                        <strong class="scripe-strong" style="color:{TextPrimary};">{s.Title}</strong> — {s.Description}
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
            $"""<table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0">{rows}</table>""",
            rtl: rtl
        );
    }

    /// <summary>Equal-width metric tiles (analytics / report emails). Max 3 per row.</summary>
    public static string Metrics(params (string Value, string Label, EmailTone Tone)[] metrics)
    {
        var width = 100 / Math.Max(metrics.Length, 1);
        var cells = string.Concat(
            metrics.Select((m, idx) =>
            {
                var (_, _, color, bg, border) = Tone(m.Tone);
                var toneSuffix = ToneClass(m.Tone);
                var isLast = idx == metrics.Length - 1;
                var cellClass = isLast ? "scripe-metric-cell scripe-metric-cell-last" : "scripe-metric-cell";
                return $"""
                    <td class="{cellClass}" width="{width}%" style="padding:0 6px;">
                      <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0">
                        <tr>
                          <td class="scripe-tone-{toneSuffix}-bg" align="center" bgcolor="{bg}" style="background-color:{bg};border:1px solid {border};border-radius:12px;padding:18px 8px;">
                            <div class="scripe-tone-{toneSuffix}-text" style="font-family:{FontStack};font-size:24px;font-weight:700;color:{color};">{m.Value}</div>
                            <div class="scripe-text-muted" style="font-family:{FontStack};font-size:11px;font-weight:600;letter-spacing:0.5px;text-transform:uppercase;color:{TextMuted};padding-top:6px;">{m.Label}</div>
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
